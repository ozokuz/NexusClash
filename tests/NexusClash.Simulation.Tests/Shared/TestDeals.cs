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

    /// <summary>Two bills fill a Trader's hold at most a few times over; it comes after 12 s and stays for 20.</summary>
    public static TradersRecord Traders { get; } = new()
    {
        Times = new EventTimesRecord { FirstAtSeconds = 12, EverySeconds = 40, NoticeSeconds = 10, StaySeconds = 20 },
        Landings = new EventGroundsRecord { Count = 3, Cells = 4, ClearCells = 1, UnfairPerMille = 250, LeastSpacing = 10 },
        QueueReach = 3f,
        GoodsPerBill = 5,
        BillSeconds = 1f,
        WantsPerMille = 1000,
        LeastWorth = 100,
        MostWorth = 120,
        LeastPaidPerMille = 1500,
        MostPaidPerMille = 1800,
        LeastAskedPerMille = 500,
        MostAskedPerMille = 700,
    };

    /// <summary>The same with Traders instead of contracts, and nothing else that moves Credits for a long time.</summary>
    public static MatchDefinitions WithTraders(System.Func<TradersRecord, TradersRecord>? edit = null) => Definitions(economy => economy with
    {
        Contracts = null,
        SettlementSeconds = 1000,
        Traders = (edit ?? (same => same))(Traders),
    });

    public static readonly DefinitionId Office = new("test_office");

    public static BrokerageRecord Brokerage { get; } = new() { LoanAmount = 20, ReturnSeconds = 15, WatchChangeSeconds = 5 };

    /// <summary>The same with <see cref="Office"/>s, and Worth and Debt as <see cref="TestDebt"/> has them. Nothing else moves Credits for a long time.</summary>
    public static MatchDefinitions WithOffices()
    {
        MatchDefinitions from = Definitions(economy => economy with
        {
            Contracts = null,
            SettlementSeconds = 1000,
            ShelfDriftPerMille = 0,
            Worth = TestDebt.Economy.Worth,
            Debt = TestDebt.Economy.Debt,
            Brokerage = Brokerage,
        });
        return from.With(
            buildings: [.. from.Buildings, from.GetBuilding(TestMatches.Shed) with { Id = Office, IsBrokersOffice = true, MaxPerSide = 1 }],
            modes: [.. from.Modes.Select(mode => mode.Economy == null ? mode : mode with { Buildings = [.. mode.Buildings, Office] })]);
    }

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
        if (match.Mode.Economy!.Traders != null)
        {
            match.AddLanding(default);
        }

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
