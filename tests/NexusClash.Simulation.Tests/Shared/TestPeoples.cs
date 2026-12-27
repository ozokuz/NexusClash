using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Wishes;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Neutral peoples in the matches of <see cref="TestLongEvents"/>: a hut in the middle of the Map between two colonies.</summary>
internal static class TestPeoples
{
    public const SideId Cyan = SideId.Cyan;
    public const SideId Orange = SideId.Orange;
    public static readonly DefinitionId Hut = new("test_hut");
    public static readonly DefinitionId Lamp = new("test_lamp");
    public static readonly BuildingRecord HutRecord = new() { Id = Hut, MaxHp = 200, SightRange = 0f, WidthCells = 3, DepthCells = 3 };
    public static readonly BuildingRecord LampRecord = HutRecord with { Id = Lamp, WidthCells = 1, DepthCells = 1, GivesLight = true };
    public static readonly Vector3 Home = new(1.5f, 0f, 0.5f);

    /// <summary>They want 5 Planks and nothing else, and give nothing.</summary>
    public static NeutralPeopleRecord Plain { get; } = new()
    {
        Id = new("plain_folk"),
        Settlement = Hut,
        Folk = TestLongEvents.Rover,
        FolkCount = 2,
        Wishes = [new BringGoods([TestLongEvents.Planks], 5, 5)],
        Crates = [new GoodAmount(TestLongEvents.Planks, 12)],
    };

    /// <summary>A match with <paramref name="peoples"/> to be staged: none lives anywhere yet.</summary>
    public static Match Begin(bool fogOfWar = false, params NeutralPeopleRecord[] peoples) => TestLongEvents.Begin(Events(peoples), fogOfWar, grounds: [new Vector3(4f, 0f, 40f)]);

    public static MapEventsRecord Events(params NeutralPeopleRecord[] peoples) => TestLongEvents.With(TestLongEvents.Barge) with
    {
        Peoples = new PeoplesRecord
        {
            Places = new PlaceSetRules { Use = new("people"), Sharing = PlaceSharing.Everyone, Sets = 3, Cells = 10, UnfairPerMille = 100, LeastWayPerMille = 200, MostWayPerMille = 900, LeastSpacing = 20 },
            Count = 3,
            MostLiking = 5,
            FlagLiking = 3,
            FlagRenown = 3,
            GrudgeCycles = 3,
            AttackRenown = 1,
            NotesKept = 4,
            Catalogue = [.. peoples],
        },
    };

    /// <summary>The same with the first of <paramref name="peoples"/> in the middle.</summary>
    public static (Match Match, EntityId People) Settle(params NeutralPeopleRecord[] peoples) => Settle(false, peoples);

    public static (Match Match, EntityId People) Settle(bool fogOfWar, params NeutralPeopleRecord[] peoples)
    {
        Match match = Begin(fogOfWar, peoples);
        EntityId people = match.StagePeople(peoples[0].Id, Home);
        Assert.False(people.IsNone, "It can't live there.");
        return (match, people);
    }

    public static PeopleView Seen(Match match, SideId? viewer, int index = 0) => TestDeals.Seen(match, viewer).Peoples[index];

    public static LikingView Liking(Match match, SideId side, SideId? viewer = null, int index = 0) => Seen(match, viewer, index).Likings.Single(liking => liking.Side == side);

    /// <summary>A Worker of <paramref name="side"/> beside a Depot next to the hut brings <paramref name="good"/> until they want no more, or for a while.</summary>
    public static void Bring(Match match, SideId side, EntityId people, DefinitionId good, int amount)
    {
        Vector3 beside = Home + new Vector3(side == Cyan ? -10f : 10f, 0f, 0f);
        BuildingState? near = match.Buildings.FirstOrDefault(building => building.Side == side && building.Definition == TestColonies.Depot && Vector3.Distance(building.Position, beside) < 3f);
        EntityId depot = near?.Id ?? TestLongEvents.Depot(match, side, beside);
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(good, amount)]);
        EntityId[] worker = TestLongEvents.Units(match, side, 1, beside + new Vector3(0f, 0f, 3f));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, side, MatchOrder.DeliverToEvent(side, worker, people, good)).Rejection);
        TestLongEvents.Run(match, 20f);
    }

    /// <summary>The Weather cycle ends: the last second of the Storm goes by.</summary>
    public static void EndCycle(Match match)
    {
        int number = match.Weather!.Number;
        match.StageWeather(WeatherPhase.Storm, 0.2f, number);
        TestLongEvents.Run(match, 0.5f);
        Assert.Equal(number + 1, match.Weather.Number);
    }
}
