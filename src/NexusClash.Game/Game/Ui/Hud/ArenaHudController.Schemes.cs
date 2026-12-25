using NexusClash.App;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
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
        }
    }

    private void UnbindSchemes()
    {
        if (_schemeInput != null)
        {
            _schemeInput.AimedSchemeChanged -= ShowAimedScheme;
            _deals.BackMarket.SchemePicked -= PickScheme;
            _schemeInput = null;
        }
    }

    private void PickScheme(DefinitionId scheme) => _schemeInput?.AimScheme(scheme);

    private void ShowAimedScheme()
    {
        _deals.BackMarket.Picked = _schemeInput?.AimedScheme;
        _deals.Refresh();
    }

    private void BindCardNews(MatchController? match)
    {
        if (_cardsOf != null && IsInstanceValid(_cardsOf))
        {
            _cardsOf.CardNews -= TellOfCard;
        }

        _cardsOf = match;
        if (match != null)
        {
            match.CardNews += TellOfCard;
        }
    }

    private void TellOfCard(TickEvent news)
    {
        MatchController match = _cardsOf!;
        switch (news)
        {
            // What the player's own Team put there is no news.
            case CardStarted started when MatchConfig.FindCard(started.Card) is CardDefinition { Target: CardTargetKind.RivalBuilding } card
                && match.LastView is MatchView view && view.TryGetBuilding(started.Building, out BuildingView at):
                NexusClashAudio.PlayCue(this, AudioCue.Alert);
                ShowNotice(SchemesText.Started(card, at, match));
                break;
            case SchemeExposed exposed:
                ShowNotice($"{SchemesText.Sentence(SchemesText.Exposed(exposed.Sender, exposed.Side, exposed.Scheme, exposed.WasCaught, match.ControlledSeat))} and paid {Hud.Market.CreditsText.Whole(exposed.Paid)}");
                break;
        }
    }
}
