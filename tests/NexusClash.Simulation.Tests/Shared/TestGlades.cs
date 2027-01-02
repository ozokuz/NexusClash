using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies of <see cref="TestColonies"/> with the Warm Stove in a Thicket in the middle of the Map, and Workers of both Sides at its edge: Cyan's in the west, Orange's in the east.</summary>
internal static class TestGlades
{
    public static readonly DefinitionId WarmStove = new("warm_stove");
    public static readonly DefinitionId LampMother = new("lamp_mother");
    public static readonly DefinitionId Thicket = new("thicket");
    public static readonly DefinitionId Rockfall = new("rockfall");
    public static readonly DefinitionId Camp = new("camp");
    public static readonly DefinitionId Gift = new("gift");
    public static readonly DefinitionId MoveIn = new("move_in");
    public static readonly DefinitionId Strip = new("strip");
    public static readonly Vector3 Middle = new(6f, 0f, 0f);

    public static Match Begin(bool fogOfWar = false, DefinitionId? cover = null, DefinitionId? faction = null, int ring = 2, DefinitionId? world = null, params string[] changes) => BeginWith(WarmStove, fogOfWar, cover, faction, ring, world, changes);

    /// <summary>The same with <paramref name="content"/> inside.</summary>
    public static Match BeginWith(DefinitionId content, bool fogOfWar = false, DefinitionId? cover = null, DefinitionId? faction = null, int ring = 2, DefinitionId? world = null, params string[] changes)
    {
        Match match = TestColonies.Begin(faction, fogOfWar: fogOfWar, world: world, changes: changes);
        match.AddGlade(Middle, content, cover ?? Thicket, ring: ring);
        return match;
    }

    /// <summary>Cyan opens the first Glade, brings all that <paramref name="choice"/> costs into a Camp and gives that answer. Returns the Camp.</summary>
    public static EntityId Answer(Match match, DefinitionId choice)
    {
        GladeChoiceRecord asked = match.ContentOf(match.Glades[0]).Find(choice)!;
        EntityId[] crew = Workers(match, SideId.Cyan, SimMath.Max(3, asked.Crew));
        CutIn(match, SideId.Cyan, crew);
        EntityId camp = AddCamp(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, Choose(match, SideId.Cyan, camp, choice));
        foreach (GoodAmount price in match.PriceFor(match.Glades[0], asked, SideId.Cyan))
        {
            Bring(match, camp, price.Good, price.Amount);
        }

        Crew(match, SideId.Cyan, camp, crew[..asked.Crew]);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Count > 0, (asked.Seconds * 2) + 10f), "The answer was never given.");
        return camp;
    }

    /// <summary>Short Economy as it ships, on flat ground, with <paramref name="content"/> in the middle and called almost at once.</summary>
    public static Match BeginShort(DefinitionId content, DefinitionId? world = null, DefinitionId? faction = null)
    {
        DefinitionId mode = new("short_economy");
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord played = shipped.EnvironmentOrDefault(world ?? TestColonies.ForestWorld).PlayedIn(mode);
        MatchModeRecord economyMode = shipped.ModeOrDefault(mode);
        GladesRecord glades = economyMode.Glades!;
        MatchDefinitions definitions = shipped.With(modes: [economyMode with
        {
            Events = null,
            Glades = glades with { Survey = glades.Survey! with { FirstSeconds = 10, NoticeSeconds = 5, EverySeconds = 300, StaySeconds = 60, OpenSeconds = 1, QuietSeconds = 1 } },
        }]);
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = mode, Environment = played.Id, Factions = [faction ?? ShippedElarans.Id, ShippedElarans.Id], FogOfWar = false, MapSize = new(64f, 64f) },
            definitions,
            TestMaps.FlatPathfinder(64, 64));
        match.AddBuilding(SideId.Cyan, match.FactionOf(SideId.Cyan).Hq, new Vector3(-22f, 0f, 0f));
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(26f, 0f, 0f));
        match.AddGlade(new Vector3(2f, 0f, 0f), content, Thicket, cells: 10);
        return match;
    }

    /// <summary>A party of <paramref name="side"/> goes to the only Glade with what <paramref name="choice"/> costs, waits for its turn and gives that answer.</summary>
    public static void AnswerShort(Match match, SideId side, DefinitionId choice) => AnswerShort(match, choice, side);

    /// <summary>The same for a party of each of <paramref name="sides"/>, one after the other.</summary>
    public static void AnswerShort(Match match, DefinitionId choice, params SideId[] sides)
    {
        GladeState glade = match.Glades[0];
        GoodAmount price = match.PriceOf(match.ContentOf(glade).Find(choice)!) is [GoodAmount first] ? first : new GoodAmount(ShippedGoods.Wood, 1);
        EntityId[] units = [.. sides.Select(side =>
        {
            match.Goods.Deposit(side, GoodsContext.SideWide, price.Good, price.Amount);
            return match.SpawnUnit(side, match.Definitions.Units.First(each => each.Gathering != null && each.Hero == null).Id, new Vector3(side == SideId.Cyan ? -6f : 13f, 0f, 0f));
        })];
        TestMapEvents.RunTo(match, 6);
        for (int i = 0; i < sides.Length; i++)
        {
            Assert.Equal(OrderRejection.None, TestMatches.Order(match, sides[i], MatchOrder.SendSurvey(sides[i], units[i], glade.Id, price.Good, price.Amount)).Rejection);
        }

        foreach (SideId side in sides)
        {
            Assert.True(TestMatches.RunUntil(match, () => Seen(match).Call!.Parties.Any(party => party.Side == side && party.TurnSeconds != null), 40f), "Its turn never came.");
            Assert.Equal(OrderRejection.None, Choose(match, side, glade.Id, choice));
        }
    }

    /// <summary>The first Glade as <paramref name="viewer"/> knows it, a Spectator for null.</summary>
    public static GladeView Seen(Match match, SideId? viewer = null) => TestDeals.Seen(match, viewer).Glades!.All[0];

    /// <summary>So many Workers of <paramref name="side"/> at their edge.</summary>
    public static EntityId[] Workers(Match match, SideId side, int count) =>
        [.. Enumerable.Range(0, count).Select(i => match.SpawnUnit(side, TestColonies.WorkerOf(match), Edge(side) + new Vector3(0f, 0f, (i * 1.2f) - (count * 0.6f))))];

    public static Vector3 Edge(SideId side) => Middle + new Vector3(side == SideId.Cyan ? -9f : 9f, 0f, 0f);

    public static OrderRejection Open(Match match, SideId side, EntityId[] workers, DefinitionId? opening = null, int width = 1) =>
        TestMatches.Order(match, side, MatchOrder.OpenGlade(side, workers, Seen(match).Id, Edge(side), opening, width)).Rejection;

    /// <summary>Workers of <paramref name="side"/> cut a lane from its edge.</summary>
    public static void CutIn(Match match, SideId side, EntityId[] workers)
    {
        Assert.Equal(OrderRejection.None, Open(match, side, workers));
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Lanes.Count == 0, 160f), "The lane was never done.");
        Assert.True(Seen(match).IsOpen);
    }

    /// <summary>A finished Camp of <paramref name="side"/> on its half of the open space.</summary>
    public static EntityId AddCamp(Match match, SideId side) => match.AddBuilding(side, Camp, Middle + new Vector3(side == SideId.Cyan ? -3f : 3f, 0f, 3f));

    public static OrderRejection Choose(Match match, SideId side, EntityId at, DefinitionId choice) => TestMatches.Order(match, side, MatchOrder.ChooseInGlade(side, at, choice)).Rejection;

    public static GladeCampView CampOf(Match match, SideId side) => Seen(match).Camps.Single(camp => camp.Side == side);

    /// <summary>Sends <paramref name="workers"/> into <paramref name="camp"/> as its crew, and waits until they are in.</summary>
    public static void Crew(Match match, SideId side, EntityId camp, params EntityId[] workers)
    {
        Assert.True(TestMatches.Order(match, side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, workers, camp)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, camp, workers), 20f), "The crew never got in.");
    }

    public static void Bring(Match match, EntityId camp, DefinitionId good, int amount) => match.StageGoods(camp, StoreRole.InTray, [new GoodAmount(good, amount)]);
}
