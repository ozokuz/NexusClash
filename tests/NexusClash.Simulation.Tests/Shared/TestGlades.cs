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
    public static readonly DefinitionId Thicket = new("thicket");
    public static readonly DefinitionId Rockfall = new("rockfall");
    public static readonly DefinitionId Camp = new("camp");
    public static readonly DefinitionId Gift = new("gift");
    public static readonly DefinitionId MoveIn = new("move_in");
    public static readonly DefinitionId Strip = new("strip");
    public static readonly Vector3 Middle = new(6f, 0f, 0f);

    public static Match Begin(bool fogOfWar = false, DefinitionId? cover = null, DefinitionId? faction = null, params string[] changes) => BeginWith(WarmStove, fogOfWar, cover, faction, changes);

    /// <summary>The same with <paramref name="content"/> in place of the Warm Stove.</summary>
    public static Match BeginWith(DefinitionId content, bool fogOfWar = false, DefinitionId? cover = null, DefinitionId? faction = null, params string[] changes)
    {
        Match match = TestColonies.Begin(faction, fogOfWar: fogOfWar, changes: changes);
        match.AddGlade(Middle, content, cover ?? Thicket);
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
        foreach (GoodAmount price in match.PriceOf(asked))
        {
            Bring(match, camp, price.Good, price.Amount);
        }

        Crew(match, SideId.Cyan, camp, crew[..asked.Crew]);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Count > 0, asked.Seconds + 10f), "The answer was never given.");
        return camp;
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
        Assert.True(TestMatches.RunUntil(match, () => Seen(match).Lanes.Count == 0, 90f), "The lane was never done.");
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
