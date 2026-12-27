using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Green Heart, which makes the Cover of other Glades grow or thin.</summary>
public sealed class GreenHeartTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly Vector3 _elsewhere = new(-24f, 0f, -20f);

    /// <summary>Lanes into other Glades grow shut from the inside, but an open Glade keeps a way in, so that nobody is ever locked in.</summary>
    [Fact]
    public void LanesGrowNarrowButNeverShut()
    {
        Match match = TestPerils.Closed("green_heart");
        GladeState other = Other(match);
        EntityId[] workers = TestGlades.Workers(match, Cyan, 3);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.OpenGlade(Cyan, workers, other.Id, _elsewhere + new Vector3(12f, 0f, 0f), new("fell"), 3)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => other.Lanes.Count > 0 && other.Lanes[0].Front == null, 400f), "The lane was never done.");
        int wide = other.Cuts.Count;

        TestGlades.CutIn(match, Cyan, workers);
        TestMatches.RunTicks(match, 20 * 60 * TickRate.TicksPerSecond);
        Assert.InRange(other.Cuts.Count, 2, wide - 1);
        EntityId visitor = match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), other.Position);
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, [visitor], TestGlades.Middle + new Vector3(-12f, 0f, 0f), 0f, 0.5f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(visitor).Position, other.Position) > 12f, 60f), "Somebody was locked in.");
    }

    /// <summary>When it sleeps, every Cover is one cell thick and nothing grows; salt takes the Cover off those near.</summary>
    [Theory]
    [InlineData("stream", false)]
    [InlineData("salt", true)]
    public void TheCoverOfOthersThins(string choice, bool opens)
    {
        Match match = TestPerils.Closed("green_heart");
        GladeState other = Other(match);
        TestGlades.Answer(match, new(choice));
        Assert.Equal(opens, other.IsOpen);
        Assert.Equal(opens ? 0 : 1, Thickness(other));
        int left = other.Cuts.Count;
        TestMatches.RunTicks(match, 130 * TickRate.TicksPerSecond);
        Assert.Equal(left, other.Cuts.Count);
    }

    private static GladeState Other(Match match)
    {
        match.AddGlade(_elsewhere, TestGlades.WarmStove, TestGlades.Thicket, ring: 3);
        return match.Glades[1];
    }

    /// <summary>How many cells of Cover stand in a straight line from the middle outwards.</summary>
    private static int Thickness(GladeState glade) => Enumerable.Range(0, glade.Screen.Cells / 2).Count(step => glade.Screen[glade.Screen.CellAt(glade.Position + new Vector3(step + 0.5f, 0f, 0.5f))]);
}
