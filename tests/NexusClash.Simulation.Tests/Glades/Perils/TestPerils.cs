using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>Perilous Glades of Long Combined on flat ground, opened by Cyan, with an HQ of Orange in the east.</summary>
internal static class TestPerils
{
    public static readonly DefinitionId Coal = new("coal");
    public static readonly DefinitionId Meat = new("meat");
    public static readonly DefinitionId Guard = new("guard");

    /// <summary>Two minutes at every edge would only make these tests slow.</summary>
    private const string OpensSoon = "modes.long_combined.Glades.Sets.0.LeastOpenSeconds=0";
    private const string OpensSoonToo = "modes.long_combined.Glades.Sets.1.LeastOpenSeconds=0";

    /// <summary>A Glade with <paramref name="content"/> inside that Cyan has just cut open.</summary>
    public static Match Opened(string content, bool fogOfWar = false, params string[] changes) => OpenedBy(null, content, fogOfWar, changes);

    /// <summary>The same between two of <paramref name="faction"/>.</summary>
    public static Match OpenedBy(DefinitionId? faction, string content, bool fogOfWar = false, params string[] changes)
    {
        Match match = ClosedFor(faction, content, fogOfWar, changes);
        TestGlades.CutIn(match, SideId.Cyan, TestGlades.Workers(match, SideId.Cyan, 3));
        TestMatches.RunTicks(match, 2);
        return match;
    }

    public static Match Closed(string content, bool fogOfWar = false, params string[] changes) => ClosedFor(null, content, fogOfWar, changes);

    public static Match ClosedFor(DefinitionId? faction, string content, bool fogOfWar = false, params string[] changes)
    {
        Match match = TestGlades.BeginWith(new DefinitionId(content), fogOfWar, faction: faction, changes: [OpensSoon, OpensSoonToo, .. changes]);
        match.AddBuilding(SideId.Orange, match.FactionOf(SideId.Orange).Hq, new Vector3(26f, 0f, 0f));
        return match;
    }

    /// <summary>A crew of <paramref name="workers"/> sets to work for <paramref name="choice"/> in a Camp of Cyan, with what it costs.</summary>
    public static (EntityId Camp, EntityId[] Crew) Begin(Match match, string choice, int workers, DefinitionId? good = null, int amount = 0)
    {
        EntityId camp = TestGlades.AddCamp(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, TestGlades.Choose(match, SideId.Cyan, camp, new DefinitionId(choice)));
        if (good is DefinitionId price)
        {
            TestGlades.Bring(match, camp, price, amount);
        }

        EntityId[] crew = TestGlades.Workers(match, SideId.Cyan, workers);
        TestGlades.Crew(match, SideId.Cyan, camp, crew);
        return (camp, crew);
    }

    public static GladeContentView Inside(Match match) => TestGlades.Seen(match).Content!;

    public static void WaitForAnswer(Match match, string choice, float seconds) =>
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Exists(answer => answer.Choice.Value == choice), seconds), $"Nobody ever answered \"{choice}\".");

    public static void WaitForClock(Match match) => Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].HasClockRun, 400f), "The clock never ran out.");

    public static UnitState TheOnly(Match match, string unit) => match.Units.Single(each => each.Definition.Value == unit);

    /// <summary>How many of <paramref name="side"/> are in the match, inside or out.</summary>
    public static int PeopleOf(Match match, SideId side) => match.UnitCountOf(side);

    public static ValueList<GladeBurdenView> Burdens(Match match) => TestDeals.Seen(match, null).Glades!.Burdens;
}
