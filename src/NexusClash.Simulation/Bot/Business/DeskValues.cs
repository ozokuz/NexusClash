using System.Linq;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What things are worth to a Bot in business: what they would sell for now, and what cards do for the base it has.</summary>
internal sealed class DeskValues(IDesk desk) : IValuer
{
    public WorthGuessRecord Guesses => desk.Rules.Guesses;

    public BotDaringRecord Daring => desk.Character.Daring;

    public double SecondsLeft => desk.SecondsLeft;

    public double ClaimWorth => LotWorth.OfClaim(desk);

    public double RenownWorth => Guesses.RenownCredits;

    public double WorthOf(GoodAmount goods) => desk.IndexOf(goods.Good) is >= 0 and int good ? desk.SaleOf(good, goods.Amount) : 0d;

    public double WorthOf(DefinitionId building)
    {
        double worth = 0d;
        foreach (GoodAmount amount in desk.Definitions.GetBuilding(building).Cost)
        {
            worth += desk.IndexOf(amount.Good) is >= 0 and int good ? amount.Amount * desk.PriceOf(good) : 0d;
        }

        return worth;
    }

    public double WorthOf(CardRecord card, DefinitionId? good)
    {
        double most = SimMath.Min(SecondsLeft / 60d, Guesses.LongestMinutes);
        double works = card.Seconds == 0 ? most : SimMath.Min(card.Seconds / 60d, most);
        double after = SimMath.Min(card.AfterSeconds / 60d, SimMath.Max(0d, most - works));
        double worth = LotWorth.PerMinute(desk, card) * works;
        bool isKnown = worth != 0d;
        foreach (CardEffect effect in card.Effects)
        {
            double? part = effect switch
            {
                ChangeSpeed speed => (card.Target == CardTargetKind.OwnSide ? desk.EarningsOfAll : BestEarnings()) * (((speed.PerMille - 1000) * works) + ((speed.AfterPerMille - 1000) * after)) / 1000d,
                MovePrice move when good is DefinitionId moved && desk.IndexOf(moved) is >= 0 and int index =>
                    desk.PriceOf(index) * (desk.SpareOf(index) + (desk.PaceOf(index) * works)) * (move.PerMille - 1000) / 1000d,
                MedalGood medal when good is DefinitionId shown && desk.IndexOf(shown) is >= 0 and int index =>
                    desk.PriceOf(index) * (desk.SpareOf(index) + SimMath.Max(0d, desk.PaceOf(index) * works)) * (medal.PerMille - 1000) / 1000d,
                LowerSideCost { Cost: LoweredCost.Charters } lower => ClaimWorth * (1000 - lower.PerMille) / 1000d,
                LowerSideCost { Cost: not (LoweredCost.Interest or LoweredCost.Freight) } lower => Guesses.OddCredits * (1000 - lower.PerMille) / 1000d * works,
                MoveSharePrice move => Guesses.OddCredits * (move.PerMille - 1000) / 1000d,
                AddByProduct more => ByProduct(more) * works,
                _ => null,
            };
            worth += part ?? 0d;
            isKnown |= part != null;
        }

        return isKnown ? worth : Guesses.OddCredits;
    }

    private double BestEarnings()
    {
        double best = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            best = building.Side == desk.Seat ? SimMath.Max(best, desk.EarningsAt(building.Id)) : best;
        }

        return best;
    }

    /// <summary>What its buildings of that kind would make besides, a minute.</summary>
    private double ByProduct(AddByProduct more)
    {
        double worth = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            if (building.Definition == more.Building && desk.View.Controlled.Contains(building.Side) && building.Detail?.AutomaticFactory?.Recipe is DefinitionId recipe && desk.IndexOf(more.Good) is >= 0 and int good)
            {
                worth += more.Amount * desk.PriceOf(good) * 60d / desk.Definitions.Recipes.First(each => each.Id == recipe).CycleSeconds;
            }
        }

        return worth;
    }
}
