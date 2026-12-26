using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Glades;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Glades in the HUD: the card of one below that of a Map event, and what is heard and marked on the Minimap when one is called, opened or answered.</summary>
public sealed partial class ArenaHudController
{
    private const float GladeCardWidth = 430f;

    /// <summary>With nothing beside it, so that its texts are shorter and it stays above the Minimap.</summary>
    private const float WideGladeCardWidth = 540f;

    [Export] private GladeCard _gladeCard = null!;

    private MatchController? _gladesOf;

    public GladeCard GladeCard => _gladeCard;

    private void MakeRoomForGlades()
    {
        _gladeCard.LookAsked += LookAt;
        _eventCard.ItemRectChanged += PlaceGladeCard;
        _eventCard.VisibilityChanged += PlaceGladeCard;
        _gladeCard.VisibilityChanged += PlaceEventCard;
        foreach (Control panel in new Control[] { _alarms, _market.Panel, _spectatorPanel.Panel, _offerCard })
        {
            panel.ItemRectChanged += PlaceGladeCard;
            panel.VisibilityChanged += PlaceGladeCard;
        }

        PlaceGladeCard();
    }

    private void BindGlades(MatchController? match)
    {
        if (_gladesOf != null && IsInstanceValid(_gladesOf))
        {
            _gladesOf.GladeNews -= HearGlade;
        }

        _gladesOf = match;
        _gladeCard.Bind(match, _boundInput);
        if (match != null)
        {
            match.GladeNews += HearGlade;
        }
    }

    /// <summary>Below the card of a Map event beside the Market's list. Without a list it takes that place, below the alarms, so that the Glade and an offer about it stay in sight.</summary>
    private void PlaceGladeCard()
    {
        bool isAtSide = !_market.Panel.Visible && !_spectatorPanel.Panel.Visible;
        _gladeCard.CustomMinimumSize = new Vector2(isAtSide && !_offerCard.Visible ? WideGladeCardWidth : GladeCardWidth, 0f);
        _gladeCard.Lowest = isAtSide ? _minimapView.GetGlobalRect().Position.Y - EffectsGap : _gladeCard.GetViewportRect().Size.Y - EffectsGap;
        _gladeCard.Fit();
        _gladeCard.HasRoom = !isAtSide || !_alarms.Visible;
        if (isAtSide)
        {
            Rect2 alarms = _alarms.GetGlobalRect();
            MoveTo(_gladeCard, _alarms.Visible ? new Vector2(alarms.Position.X, alarms.End.Y + EffectsGap) : alarms.Position);
            return;
        }

        Rect2 above = _eventCard.GetGlobalRect();
        MoveTo(_gladeCard, _eventCard.Visible ? new Vector2(above.Position.X, above.End.Y + EffectsGap) : BelowStockpileBar(above.Position, _gladeCard));
    }

    private void HearGlade(TickEvent news)
    {
        GladeView? glade = news switch
        {
            GladeCalled called => Find(called.Glade),
            GladeOpened opened => Find(opened.Glade),
            GladeAnswered answered => Find(answered.Glade),
            GladeAsked asked => Find(asked.Glade),
            _ => null,
        };
        NexusClashAudio.PlayCue(this, news switch
        {
            GladeCalled => AudioCue.EventCall,
            GladeBlasted => AudioCue.Thunder,
            RelicRang => AudioCue.StormBell,
            RelicStolen => AudioCue.EventCall,
            GladeAnswered => AudioCue.EventOver,
            _ => AudioCue.Forecast,
        });
        string text = GladeText.News(news, glade, _gladesOf!.ControlledSeat, _gladesOf.Config);
        if (text.Length > 0)
        {
            ShowNotice(text);
        }

        _minimapView.Ping(news.Position.ToGodot());

        GladeView? Find(EntityId id) => _gladesOf!.LastView?.Glades?.Find(id);
    }
}
