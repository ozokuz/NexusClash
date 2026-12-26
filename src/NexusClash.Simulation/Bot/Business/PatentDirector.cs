using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>Makes the choices that some Patents ask of whoever has them or a licence for them: which Good is the brand or stands in for others, and which factories run without a crew.</summary>
internal sealed class PatentDirector
{
    /// <summary>How much better another choice has to be than the one it made, so that it doesn't go back and forth.</summary>
    private const double Better = 1.5d;

    private readonly Delays<EntityId> _choices;

    public PatentDirector(MatchRandom random) => _choices = new Delays<EntityId>(random);

    public void Tick(IDesk desk)
    {
        foreach (CardView card in desk.View.Cards)
        {
            if (!card.IsWorking || card.Target.Side != desk.Seat)
            {
                continue;
            }

            foreach (CardEffect effect in desk.CardOf(card.Card).Effects)
            {
                MatchOrder? order = effect switch
                {
                    BrandGood brand when card.Named == null => Name(desk, card, PatentGains.BestBrand(desk, brand)?.Good),
                    ReplaceRawGoods when card.SecondsToNaming <= 0f => Name(desk, card, PatentGains.BestStandIn(desk)?.Good),
                    RunWithoutCrew run => Choose(desk, card, run),
                    _ => null,
                };
                if (order != null && _choices.IsDue(card.Id, desk.Seconds, desk.Rules.AnswerLeastSeconds, desk.Rules.AnswerMostSeconds))
                {
                    _choices.Forget(card.Id);
                    desk.Does(order);
                }
            }
        }
    }

    /// <summary>True while it could name a brand, for which it has to know what rivals make.</summary>
    public static bool LacksBrand(IDesk desk) => desk.View.Cards.Any(card => card.IsWorking && card.Target.Side == desk.Seat && card.Named == null && desk.CardOf(card.Card).EffectOf<BrandGood>() != null);

    private static MatchOrder? Name(IDesk desk, CardView card, DefinitionId? good) => good is DefinitionId named && named != card.Named ? MatchOrder.NameGood(desk.Seat, card.Id, named) : null;

    /// <summary>The next factory to run without a crew, or the one to give up for a much better one.</summary>
    private static MatchOrder? Choose(IDesk desk, CardView card, RunWithoutCrew run)
    {
        EntityId best = EntityId.None;
        EntityId worst = EntityId.None;
        double most = 0d;
        double least = double.PositiveInfinity;
        foreach (BuildingView building in desk.View.Buildings)
        {
            double gain = desk.CrewlessGainAt(building.Id);
            if (card.Chosen.Contains(building.Id))
            {
                (worst, least) = gain < least ? (building.Id, gain) : (worst, least);
            }
            else if (gain > most && desk.View.Controlled.Contains(building.Side))
            {
                (best, most) = (building.Id, gain);
            }
        }

        return best.IsNone ? null
            : card.Chosen.Count < run.Buildings ? MatchOrder.ChooseBuilding(desk.Seat, card.Card, best, isChosen: true)
            : most > least * Better ? MatchOrder.ChooseBuilding(desk.Seat, card.Card, worst, isChosen: false)
            : null;
    }
}
