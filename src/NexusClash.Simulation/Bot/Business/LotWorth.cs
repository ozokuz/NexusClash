using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What the lots of the Auction House are worth to a Bot, by what they do for the base it has now and the Debt it lives with.</summary>
internal static class LotWorth
{
    /// <summary>What <paramref name="patent"/> is worth to it if it has that from now on.</summary>
    public static double OfPatent(IDesk desk, CardRecord patent)
    {
        double worth = PerMinute(desk, patent) * SimMath.Min(desk.Rules.PatentMinutes, SimMath.Max(0d, desk.SecondsLeft) / 60d);
        foreach (CardEffect effect in patent.Effects)
        {
            // It counts once, at the Closing Bell or when somebody buys its Shares.
            worth += effect switch
            {
                LowerSideCost { Cost: LoweredCost.DebtInWorth } lower => DebtOf(desk) * (1000 - lower.PerMille) / 1000d,
                RaiseHeldSharePrice raise => Kept(desk, raise),
                _ => 0d,
            };
        }

        return worth;
    }

    /// <summary>What one more Claim saves it: its part of the next Charter, and less while it has a Claim to spare.</summary>
    public static double OfClaim(IDesk desk)
    {
        if (desk.Economy.Land is not { Charters.Count: > 0 } land || desk.View.SideOf(desk.Seat)?.Land is not SideLandView own)
        {
            return 0d;
        }

        CharterRecord charter = land.Charters[SimMath.Min(own.Charters, land.Charters.Count - 1)];
        double cost = charter.Credits;
        foreach (GoodAmount amount in charter.Goods)
        {
            cost += desk.IndexOf(amount.Good) is >= 0 and int good ? amount.Amount * desk.PriceOf(good) : 0d;
        }

        return cost / SimMath.Max(1, land.ClaimsPerCharter) * (own.ClaimsInUse < own.Claims ? desk.Rules.SpareClaimPerMille / 1000d : 1d);
    }

    /// <summary>What a Deposit of <paramref name="fill"/> is worth that comes for whoever buys it: what its Goods sell for, less the work to take it apart. What is inside nobody knows.</summary>
    public static double OfComing(IDesk desk, DefinitionId fill)
    {
        if (desk.Definitions.EnvironmentOrDefault(desk.World).PlayedIn(desk.Mode.Id).FindFill(fill) is not FillRecord piece || desk.IndexOf(piece.Good) is not (>= 0 and int good))
        {
            return 0d;
        }

        return SimMath.Max(0d, desk.SaleOf(good, piece.At(piece.UsualDensity).Amount) - (piece.SecondsToRemove / 60d * desk.HandWorth));
    }

    /// <summary>What <paramref name="patent"/> brings or saves it a minute.</summary>
    public static double PerMinute(IDesk desk, CardRecord patent)
    {
        double worth = 0d;
        foreach (CardEffect effect in patent.Effects)
        {
            worth += effect switch
            {
                WaiveInputs waived => Waived(desk, waived),
                DigEmptyDeposits dig => Dug(desk, dig),
                LowerSideCost { Cost: LoweredCost.Interest } lower when desk.Economy.Debt is DebtRecord debt =>
                    DebtOf(desk) * debt.InterestPerMille / 1000d * 60d / desk.Economy.SettlementSeconds * (1000 - lower.PerMille) / 1000d,
                LowerSideCost { Cost: LoweredCost.Freight } lower => desk.FreightOfAll * (1000 - lower.PerMille) / 1000d,
                BrandGood brand => PatentGains.BestBrand(desk, brand)?.PerMinute ?? 0d,
                ReplaceRawGoods => PatentGains.BestStandIn(desk)?.PerMinute ?? 0d,
                RunWithoutCrew run => PatentGains.WithoutCrew(desk, run.Buildings),
                DelaySales late => PatentGains.SoldLate(desk, late.Seconds),
                WelcomeRivalNeighbours => PatentGains.AmongRivals(desk),
                HearNewsEarly => desk.Rules.EarlyNewsCredits,
                _ => 0d,
            };
        }

        return worth;
    }

    /// <summary>False for a Patent of which the Bot can make no use: it never folds up a building, and it may have no crews to do without.</summary>
    public static bool IsOfUse(IDesk desk, CardRecord patent) =>
        patent.Effects.Any(effect => effect is not FoldBuildings && (effect is not RunWithoutCrew run || PatentGains.WithoutCrew(desk, run.Buildings) > 0d));

    /// <summary>What rivals pay more for the Shares it reckons they take from it.</summary>
    private static double Kept(IDesk desk, RaiseHeldSharePrice raise) => desk.View.SideOf(desk.Seat)?.Shares is not SideSharesView shares ? 0d
        : SimMath.Min(desk.Rules.SharesTaken, shares.Holders.Count(holder => holder == desk.Seat)) * BusinessWorld.ToDouble(shares.Prices.Held) * (raise.PerMille - 1000) / 1000d;

    /// <summary>The Debt it reckons with: what it owes, or a part of what it lets itself owe.</summary>
    private static double DebtOf(IDesk desk) => SimMath.Max(-desk.Cash, desk.DebtLimit * desk.Character.EarlyDebtPerMille / 1000d * desk.Rules.ExpectedDebtPerMille / 1000d);

    /// <summary>What its factories no longer have to buy; for the best of them that it could still build when it has none.</summary>
    private static double Waived(IDesk desk, WaiveInputs waived)
    {
        double saved = 0d;
        double possible = 0d;
        foreach (FactoryRecipeRecord recipe in desk.Definitions.Recipes)
        {
            if (!waived.Changes(recipe))
            {
                continue;
            }

            double batch = 0d;
            foreach (GoodAmount input in recipe.Inputs)
            {
                batch += waived.Goods.Contains(input.Good) && desk.IndexOf(input.Good) is >= 0 and int good ? input.Amount * desk.PriceOf(good) : 0d;
            }

            double perMinute = batch * 60d / recipe.CycleSeconds;
            foreach (BuildingView building in desk.View.Buildings)
            {
                saved += building.Detail?.AutomaticFactory?.Recipe == recipe.Id && desk.View.Controlled.Contains(building.Side)
                    ? perMinute * SimMath.Max(1, desk.Definitions.GetBuilding(building.Definition).Places) : 0d;
            }

            possible = SimMath.Max(possible, perMinute);
        }

        return saved > 0d ? saved : possible;
    }

    /// <summary>What its Stations would still bring once their Deposits are empty, by how empty those it knows are by now.</summary>
    private static double Dug(IDesk desk, DigEmptyDeposits dig)
    {
        double left = 0d;
        double all = 0d;
        foreach (DepositView deposit in desk.View.Deposits)
        {
            left += deposit.Yield;
            all += deposit.MaxYield;
        }

        double earned = 0d;
        foreach (BuildingView building in desk.View.Buildings)
        {
            earned += desk.View.Controlled.Contains(building.Side) && desk.Definitions.GetBuilding(building.Definition).StationGood != null ? desk.EarningsAt(building.Id) : 0d;
        }

        return all <= 0d ? 0d : earned * (1d - (left / all)) * dig.SpeedPerMille / 1000d;
    }
}
