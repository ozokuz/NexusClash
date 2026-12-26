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
    [Export] private GladeCard _gladeCard = null!;

    private MatchController? _gladesOf;

    public GladeCard GladeCard => _gladeCard;

    private void MakeRoomForGlades()
    {
        _gladeCard.LookAsked += LookAt;
        _eventCard.ItemRectChanged += PlaceGladeCard;
        _eventCard.VisibilityChanged += PlaceGladeCard;
        _gladeCard.VisibilityChanged += PlaceEventCard;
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

    private void PlaceGladeCard()
    {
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
            _ => null,
        };
        NexusClashAudio.PlayCue(this, news switch
        {
            GladeCalled => AudioCue.EventCall,
            GladeBlasted => AudioCue.Thunder,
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
