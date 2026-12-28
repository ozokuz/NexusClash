using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Glades;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Glades in the HUD: the panel with the card of one, and what is heard and marked on the Minimap when one is called, opened or answered.</summary>
public sealed partial class ArenaHudController
{
    [Export] private GladeCard _gladeCard = null!;

    private MatchController? _gladesOf;

    /// <summary>Whether the panel opened for a Glade the player clicked, and so goes when they let go of that.</summary>
    private bool _isOpenForGlade;

    /// <summary>What the panel says while there is no card in it.</summary>
    [Export] private Label _noGlade = null!;

    public GladeCard GladeCard => _gladeCard;

    private void MakeRoomForGlades() => _gladeCard.LookAsked += LookAt;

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

    private void RefreshGlades()
    {
        _panels[HudPanelTable.Glades].IsAvailable = _gladeCard.HasGlades;
        _gladeCard.Room = CardRoom();
        UiKit.SetActive(_noGlade, !_gladeCard.Visible);
    }

    /// <summary>A player who clicks a Glade wants its card.</summary>
    private void FollowPickedGlade() => FollowGlade(_boundInput?.PickedGlade.IsNone == false);

    /// <summary>So does one who selects a Camp, which is told there what to work for.</summary>
    private void FollowSelectedCamp() => FollowGlade(_gladeCard.HasCampSelected);

    private void FollowGlade(bool isAskedNow)
    {
        if (isAskedNow)
        {
            _isOpenForGlade = (_isOpenForGlade || !_panels.IsOpen(HudPanelTable.Glades)) && _panels.Open(HudPanelTable.Glades);
        }
        else if (_isOpenForGlade && _boundInput?.PickedGlade.IsNone != false && !_gladeCard.HasCampSelected)
        {
            _isOpenForGlade = false;
            if (!_panels.IsPinned(HudPanelTable.Glades))
            {
                _panels.Close(HudPanelTable.Glades);
            }
        }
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
            RelicRang or RelicStolen => AudioCue.RelicRings,
            GladeAnswered => AudioCue.EventOver,
            GladeOpened opened when GladeText.IsForbidden(opened, glade, _gladesOf!.Config) => AudioCue.ForbiddenOpens,
            GladeOpened when glade?.Danger == GladeDanger.Perilous => AudioCue.GladeWakes,
            ForbiddenNews { Kind: ForbiddenNewsKind.StarLoose or ForbiddenNewsKind.GiantAwake or ForbiddenNewsKind.StormsCameBack or ForbiddenNewsKind.GladeWoke or ForbiddenNewsKind.GuardianTurned } => AudioCue.GladeWakes,
            ForbiddenNews => AudioCue.Forecast,
            _ => AudioCue.GladeOpens,
        });
        string text = GladeText.News(news, glade, _gladesOf!.ControlledSeat, _gladesOf.Config);
        // A call is a notice until its parties are back.
        if (text.Length > 0 && news is not GladeCalled)
        {
            ShowNotice(text);
        }

        _minimapView.Ping(news.Position.ToGodot());

        GladeView? Find(EntityId id) => _gladesOf!.LastView?.Glades?.Find(id);
    }
}
