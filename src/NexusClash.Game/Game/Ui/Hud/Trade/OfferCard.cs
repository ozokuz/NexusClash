using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Glades;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Trade;

/// <summary>
/// The offer somebody makes the player, authored in offer_card.tscn: this for that, who drives, who bears a loss, how long it waits, and yes or no. It shows the oldest one; the next comes
/// when that is answered. An offer that no Side made is an event's (#134), and has nobody to mute.
/// </summary>
public sealed partial class OfferCard : PanelContainer
{
    [Export] private Label _title = null!;
    [Export] private Label _clock = null!;
    [Export] private Label _gets = null!;
    [Export] private Label _gives = null!;
    [Export] private Label _drives = null!;
    [Export] private Label _risk = null!;
    [Export] private Label _more = null!;
    [Export] private UiButton _yesButton = null!;
    [Export] private UiButton _noButton = null!;
    [Export] private UiButton _muteButton = null!;

    private MatchController? _match;

    public string Title => _title.Text;
    public string GetsText => _gets.Text;
    public string GivesText => _gives.Text;
    public string DrivesText => _drives.Text;
    public string RiskText => _risk.Visible ? _risk.Text : string.Empty;
    public UiButton YesButton => _yesButton;
    public UiButton NoButton => _noButton;
    public UiButton MuteButton => _muteButton;

    private SideId? Side => _match != null && IsInstanceValid(_match) ? _match.ControlledSeat : null;

    private OfferCardView? Card => Side is SideId side ? _match!.LastView?.SideOf(side)?.Offers?.Open.FirstOrDefault(card => card.Terms.To == side) : null;

    public override void _Ready() => UiKit.AddTooltip(_muteButton, () => new TooltipContent
    {
        Title = _muteButton.Text,
        Body = "This offer goes away, and it can't make you another. The trade panel lets it speak again.",
    });

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.OfferNews -= Hear;
        }

        _match = match;
        if (match != null)
        {
            match.OfferNews += Hear;
        }

        Refresh();
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Shows what the last view says.</summary>
    public void Refresh()
    {
        OfferCardView? card = Card;
        UiKit.SetActive(this, card != null);
        if (card == null || Side is not SideId side)
        {
            return;
        }

        MatchGoods goods = _match!.Config.Goods;
        EntityId? help = OfferTerms.HelpIn(card.Terms.Asks) ?? OfferTerms.HelpIn(card.Terms.Gives);
        string other = card.From is SideId from ? SideNames.Of(from) : string.Empty;
        UiKit.SetText(_title, help is EntityId asker && card.From == null ? $"{OffersText.NameOf(asker, _match.LastView)} asks for help" : card.From == null ? "An offer" : card.Terms.Gives.Count == 0 ? $"{other} asks you for something" : card.Terms.Asks.Count == 0 ? $"{other} wants to give you something" : $"{other} offers you a trade");
        UiKit.SetText(_clock, ShockText.Clock(card.SecondsLeft));
        UiKit.SetText(_gets, card.Terms.SharedChoice is (DefinitionId choice, EntityId at) && _match.LastView?.Glades?.Find(at) is GladeView glade
            ? GladeText.Shared(choice, glade, _match.Config) : card.From == null && help != null ? "what its card says" : OffersText.Of(card.Terms.Gives, goods, card.Terms.Times, _match.LastView) + (card.Terms.IsPromise ? ", promised before the next Storm" : string.Empty));
        GoodAmount? due = OfferTerms.GoodOf(card.Terms.Asks);
        int have = due is GoodAmount asked ? _match.LastView!.SideOf(side)?.Goods?[asked.Good] ?? 0 : 0;
        UiKit.SetText(_gives, OffersText.Of(card.Terms.Asks, goods, card.Terms.Times, _match.LastView) + (card.Advance > 0 ? $", {card.Advance} of them at once" : string.Empty) + (due == null ? string.Empty : $". You have {have}"));
        _gives.ThemeTypeVariation = (due is GoodAmount part && have < (card.Advance > 0 ? card.Advance : part.Amount) ? UiTextStyle.SmallBoldBad : UiTextStyle.SmallBold).Variation;
        string drives = card.From is SideId maker ? OffersText.Drives(card.Terms, card.Driver, side, maker, card.Port) : string.Empty;
        string risk = drives.Length > 0 ? OffersText.Risk(card.Terms.Risk) : string.Empty;
        string promise = help != null ? OffersText.Promise(_match) : string.Empty;
        UiKit.SetActive(_drives, drives.Length > 0);
        UiKit.SetText(_drives, drives);
        UiKit.SetActive(_risk, risk.Length + promise.Length > 0);
        UiKit.SetText(_risk, risk.Length > 0 && promise.Length > 0 ? $"{risk}. {promise}" : risk + promise);
        int others = _match.LastView!.SideOf(side)!.Offers!.Open.Count(open => open.Terms.To == side) - 1;
        UiKit.SetActive(_more, others > 0);
        UiKit.SetText(_more, others == 1 ? "1 more offer waits" : $"{others} more offers wait");
        UiKit.SetActive(_muteButton, card.From != null);
        _muteButton.Text = $"Mute {other}";
    }

    /// <summary>Connected in offer_card.tscn, bound to true for yes and false for no.</summary>
    public void OnAnswerPressed(bool isYes)
    {
        if (Side is SideId side && Card is OfferCardView card)
        {
            HudOrders.Give(this, _match, MatchOrder.AnswerOffer(side, card.Id, isYes));
        }
    }

    /// <summary>Connected in offer_card.tscn.</summary>
    public void OnMutePressed()
    {
        if (Side is SideId side && Card?.From is SideId from)
        {
            HudOrders.Give(this, _match, MatchOrder.MuteOffers(side, from, isMuted: true));
        }
    }

    private void Hear(TickEvent news)
    {
        if (news is OfferMade && news.Side == Side)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Bell);
        }
    }
}
