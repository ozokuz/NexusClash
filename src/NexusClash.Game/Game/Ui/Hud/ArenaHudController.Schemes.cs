using NexusClash.App;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Schemes;

namespace NexusClash.Ui.Hud;

/// <summary>Schemes in the HUD: passes one picked from the pocket on to the bound player input, and tells what cards begin to do to the player and who was exposed.</summary>
public sealed partial class ArenaHudController
{
    private HumanPlayerInput? _schemeInput;
    private MatchController? _cardsOf;

    private void BindSchemes()
    {
        UnbindSchemes();
        _schemeInput = _boundInput;
        if (_schemeInput != null)
        {
            _schemeInput.AimedSchemeChanged += ShowAimedScheme;
            _deals.BackMarket.SchemePicked += PickScheme;
            _market.AimedAt = good => _schemeInput.ConfirmSchemeOnGood(good) || _schemeInput.ConfirmRelicOnGood(good);
            _rivals.AimedAt = _schemeInput.ConfirmSchemeOnSide;
        }
    }

    private void UnbindSchemes()
    {
        if (_schemeInput != null)
        {
            _schemeInput.AimedSchemeChanged -= ShowAimedScheme;
            _deals.BackMarket.SchemePicked -= PickScheme;
            _market.AimedAt = null;
            _rivals.AimedAt = null;
            _schemeInput = null;
        }
    }

    private void PickScheme(DefinitionId scheme) => _schemeInput?.AimScheme(scheme);

    private void ShowAimedScheme()
    {
        _deals.BackMarket.Picked = _schemeInput?.AimedScheme;
        if (_schemeInput is { AimsAtASide: true })
        {
            _panels.Open(HudPanelTable.Rivals);
        }

        if (_schemeInput is { AimsAtAGood: true } && !_panels.IsOpen(HudPanelTable.Market) && !_panels.IsOpen(HudPanelTable.SmallMarket))
        {
            _panels.Open(HudPanelTable.Market);
        }

        _deals.Refresh();
    }

    private void BindCardNews(MatchController? match)
    {
        if (_cardsOf != null && IsInstanceValid(_cardsOf))
        {
            _cardsOf.CardNews -= TellOfCard;
        }

        _rivals.OwnSharesFell -= TellOfRumour;
        _market.NewsAsked -= LookIntoNews;

        _cardsOf = match;
        if (match != null)
        {
            match.CardNews += TellOfCard;
            _rivals.OwnSharesFell += TellOfRumour;
            _market.NewsAsked += LookIntoNews;
        }
    }

    private void TellOfRumour()
    {
        NexusClashAudio.PlayCue(this, AudioCue.Scheme);
        ShowNotice("Somebody makes your Shares cheap for everybody");
    }

    private void LookIntoNews(TickerEntry news)
    {
        if (_cardsOf?.ControlledSeat is SideId player && news.Subject is CardTarget subject)
        {
            HudOrders.Give(this, _cardsOf, MatchOrder.LookIntoNews(player, news.Tick, subject));
        }
    }

    private void TellOfCard(TickEvent news)
    {
        MatchController match = _cardsOf!;
        switch (news)
        {
            // What the player's own Team put there is no news.
            case CardStarted started when MatchConfig.FindCard(started.Card) is CardDefinition { Target: CardTargetKind.RivalBuilding or CardTargetKind.RivalPlace } card
                && match.LastView is MatchView view && view.TryGetBuilding(started.Building, out BuildingView at):
                NexusClashAudio.PlayCue(this, AudioCue.Scheme);
                TellOfOthers(at.Side, SchemesText.Started(card, at, match));
                break;
            case CardStarted started when started.Building.IsNone && MatchConfig.FindCard(started.Card) is CardDefinition { Target: CardTargetKind.RivalPlace } card:
                NexusClashAudio.PlayCue(this, AudioCue.Scheme);
                TellOfOthers(started.Side, SchemesText.StartedAtStake(card, started.Side, match));
                break;
            case ClosingInsured insured:
                ShowNotice($"{MatchConfig.GetCardDisplayName(insured.Card)}: {(match.Controls(insured.Side) ? "you get" : $"{SideNames.Of(insured.Side)} gets")} {Hud.Market.CreditsText.Whole(insured.Paid)} for the building that was closed");
                break;
            case SchemeExposed exposed:
                NexusClashAudio.PlayCue(this, AudioCue.Exposed);
                ShowNotice($"{SchemesText.Sentence(SchemesText.Exposed(exposed.Sender, exposed.Side, exposed.Scheme, exposed.WasCaught, match.ControlledSeat))} and paid {Hud.Market.CreditsText.Whole(exposed.Paid)}");
                break;
        }
    }

    /// <summary>What hits a Side of the player stands in the notices as long as it works, and so does everything for a Spectator.</summary>
    private void TellOfOthers(SideId victim, string news)
    {
        if (_cardsOf is { ControlledSeat: not null } match && !match.Controls(victim))
        {
            ShowNotice(news);
        }
    }
}
