using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestBuyouts"/>'s Match mode, in a world with one shock that touches Wood and Metal, on flat ground. There is no Back Market, so shocks have to do without one.</summary>
internal static class TestShocks
{
    public const int FirstAt = 40;
    public const int Every = 60;
    public const int Notice = 12;
    public const int Stay = 10;

    /// <summary>How much earlier than everybody a Side with a <see cref="Vane"/> gets the forecast.</summary>
    public const int VaneSeconds = 4;
    public const int ReadCredits = 60;

    public static readonly DefinitionId Rain = new("test_rain");
    public static readonly DefinitionId Vane = new("test_vane");

    /// <summary>Mild, sources of Wood and Metal work at half their speed and Wood costs half as much again; hard, they stand still and it costs twice as much.</summary>
    private static ShockRecord ShockOf(int stay) => new()
    {
        Id = Rain,
        Mild = Strength("mild", 500, 1500, stay),
        Hard = Strength("hard", 0, 2000, stay),
    };

    public static ShocksRecord Shocks { get; } = new()
    {
        Times = new EventTimesRecord { FirstAtSeconds = FirstAt, EverySeconds = Every, NoticeSeconds = Notice, StaySeconds = Stay },
        ReadCredits = ReadCredits,
        ClearBeforeBellSeconds = 60,
        Cover = new CardRecord { Id = new("test_cover"), Target = CardTargetKind.OwnBuilding, Effects = [new WorkThroughShocks()] },
        CoverPrices = [new GoodAmount(ShippedGoods.Wood, 5), new GoodAmount(ShippedGoods.Ore, 6)],
    };

    /// <summary>A match whose shocks are all hard, or all mild. Every Side has 5000 Credits, and 50 Wood and Ore.</summary>
    public static Match OnFlatGround(
        bool isHard = true, MatchFormat format = MatchFormat.FreeForAllThree, bool fogOfWar = false, int stay = Stay, bool hasDeposits = true, PatentsRecord? patents = null, SchemesRecord? schemes = null, ValueList<ShockCardRecord>? hard = null, PatienceRecord? patience = null)
    {
        EconomyRecord economy = TestBuyouts.Economy with { TickerLength = 12, ShelfDriftPerMille = 0, SettlementSeconds = 1000, Patents = patents, Schemes = schemes, Shocks = Shocks with { HardPerMille = isHard ? 1000 : 0, Times = Shocks.Times with { StaySeconds = stay } } };
        // The Workers are there to crew a Vane.
        MatchDefinitions from = TestLand.Definitions(economy: economy).WithFaction(faction => faction with { OpeningUnits = [new OpeningUnits(TestMatches.Worker, 1)] });
        from = from.With(
            goods: [.. from.Goods.Select(good => good.Id == ShippedGoods.Metal ? good with { Price = 30, NormalShelf = 20 } : good)],
            buildings: [.. from.Buildings, from.GetBuilding(TestMatches.Shed) with { Id = Vane, ForecastSeconds = VaneSeconds, Places = 1, Crew = new CrewRecord { EmptySpeed = 0f, Members = [new CrewMemberRecord(TestMatches.Worker, 1f)] } }],
            environments: [from.Environments[0] with { Shocks = [hard == null ? ShockOf(stay) : ShockOf(stay) with { Hard = hard }], Patience = patience }]);
        Match match = TestLand.OnFlatGround(fogOfWar: fogOfWar, definitions: from, format: format);
        foreach (SideId side in MatchFormats.Sides(format))
        {
            TestDebt.Give(match, side, 5000, []);
            TestMatches.SetGoods(match, side, ShippedGoods.Of(wood: 50, ore: 50));
        }

        if (hasDeposits)
        {
            match.AddDeposit(ShippedGoods.Wood, new Vector3(18f, 0f, 18f), 1000);
            match.AddDeposit(ShippedGoods.Ore, new Vector3(-18f, 0f, 18f), 1000);
        }

        return match;
    }

    /// <summary>Runs until <paramref name="seconds"/> of the match have passed.</summary>
    public static void RunTo(Match match, int seconds) => TestMatches.RunTicks(match, (int)((seconds * TickRate.TicksPerSecond) - match.Tick));

    public static OrderRejection Read(Match match, SideId side) => TestMatches.Order(match, side, MatchOrder.ReadForecast(side)).Rejection;

    public static OrderRejection Cover(Match match, SideId side, EntityId building, DefinitionId? with = null) =>
        TestMatches.Order(match, side, MatchOrder.CoverBuilding(side, building, with ?? ShippedGoods.Ore)).Rejection;

    /// <summary>A Metal Factory of <paramref name="side"/> at work.</summary>
    public static EntityId Factory(Match match, SideId side, Vector3 at)
    {
        EntityId factory = match.AddBuilding(side, TestMatches.MetalFactory, at);
        Assert.NotNull(match.GetBuilding(factory).AutomaticFactory);
        return factory;
    }

    private static ValueList<ShockCardRecord> Strength(string name, int speed, int price, int stay) =>
    [
        new ShockCardRecord(new CardRecord { Id = new($"test_{name}_sources"), Target = CardTargetKind.World, Seconds = stay, Effects = [new SlowSources([ShippedGoods.Wood, ShippedGoods.Metal], speed)] }, []),
        new ShockCardRecord(new CardRecord { Id = new($"test_{name}_price"), Target = CardTargetKind.Good, Seconds = stay, Effects = [new MovePrice(price)] }, [ShippedGoods.Wood]),
    ];
}
