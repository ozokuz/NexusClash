using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestLand"/>'s Match mode with contracts, on flat ground where Wood and Ore can be gathered and Crystal lies with no Station for it.</summary>
internal static class TestDeals
{
    public static ContractsRecord Contracts { get; } = new()
    {
        Offers = 3,
        OpensAtSeconds = 2,
        RefillSeconds = 5,
        LeastWorth = 200,
        MostWorth = 300,
        LeastPricePerMille = 1200,
        MostPricePerMille = 1500,
        LeastTermSeconds = 20,
        MostTermSeconds = 30,
        LastCallSeconds = 8,
        PenaltyPerMille = 500,
    };

    public static MatchDefinitions Definitions(System.Func<EconomyRecord, EconomyRecord>? edit = null)
    {
        MatchDefinitions from = TestLand.Definitions();
        return from.With(modes: [.. from.Modes.Select(mode => mode.Economy is not EconomyRecord economy ? mode : mode with
        {
            Economy = (edit ?? (same => same))(economy with { Contracts = Contracts }),
        })]);
    }

    public static Match OnFlatGround(
        int eventSeed = 1, MatchFormat format = MatchFormat.OneVsOne, bool fogOfWar = false, MatchDefinitions? definitions = null, int size = 48)
    {
        Match match = new(
            new MatchStartSettings(format, 7) { Mode = TestEconomy.Mode.Id, MapSize = new(size, size), FogOfWar = fogOfWar, EventSeed = eventSeed },
            definitions ?? Definitions(),
            TestMaps.FlatPathfinder(size, size));
        match.AddDeposit(ShippedGoods.Wood, new Vector3(18f, 0f, 18f), 100);
        match.AddDeposit(ShippedGoods.Ore, new Vector3(-18f, 0f, 18f), 100);
        match.AddDeposit(ShippedGoods.Crystal, new Vector3(18f, 0f, -18f), 100);
        return match;
    }

    /// <summary>Runs until the board is open and has <paramref name="side"/> sign its first contract.</summary>
    public static Contract Sign(Match match, SideId side = SideId.Cyan)
    {
        Assert.True(TestMatches.RunUntil(match, () => match.Contracts.Any(contract => contract.Side == null), 60f));
        Contract offer = match.Contracts.First(contract => contract.Side == null);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, side, MatchOrder.SignContract(side, offer.Id)).Rejection);
        return match.ContractOf(side)!;
    }

    /// <summary>What <paramref name="side"/>, or a Spectator for null, is sent.</summary>
    public static MatchView Seen(Match match, SideId? side) =>
        MatchSnapshot.Decode(MatchSnapshot.Encode(Observer.Observe(match, side is SideId own ? Viewer.Of(own) : Viewer.Spectator), [])).View;
}
