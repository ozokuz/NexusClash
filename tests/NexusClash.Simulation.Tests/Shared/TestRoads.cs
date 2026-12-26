using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Roads drawn by Cyan in the matches of <see cref="TestColonies"/>. Points are on the ground, and a road goes along X first.</summary>
internal static class TestRoads
{
    public static readonly DefinitionId Steel = new("steel");
    public static readonly DefinitionId Bricks = new("bricks");

    /// <summary>A match between two Clankers, whose roads are there at once, with Goods for plenty of every kind.</summary>
    public static Match BeginAtOnce(bool fogOfWar = false, System.Func<CartsRecord, CartsRecord>? carts = null)
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, fogOfWar, carts: carts);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [new(TestColonies.Stone, 200), new(Steel, 100), new(TestColonies.Planks, 100)]);
        return match;
    }

    public static OrderOutcome Place(Match match, RoadKind kind, Vector3 from, Vector3 to, params EntityId[] workers) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.PlaceRoad(SideId.Cyan, kind, CellOf(match, from), CellOf(match, to), alongXFirst: true, workers));

    public static OrderOutcome TearUp(Match match, Vector3 from, Vector3 to, params EntityId[] workers) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.TearUpRoad(SideId.Cyan, CellOf(match, from), CellOf(match, to), alongXFirst: true, workers));

    /// <summary>Lays a road at once; fails when any of it was refused.</summary>
    public static void Lay(Match match, RoadKind kind, Vector3 from, Vector3 to)
    {
        OrderOutcome outcome = Place(match, kind, from, to);
        Assert.True(outcome.Succeeded, $"No {kind} from {from} to {to}: {outcome.Rejection}.");
    }

    public static RoadCell At(Match match, Vector3 point) => match.Roads!.At(point);

    public static int LaidOf(Match match, RoadKind kind) => match.Roads!.Codes.ToArray().Count(code => new RoadCell(code).Kind == kind);

    /// <summary>Runs until the Rail-bed laid so far stands in the way.</summary>
    public static void WaitForRails(Match match) =>
        TestMatches.RunTicks(match, (int)(match.Mode.Roads!.RailBatchSeconds * TickRate.TicksPerSecond) + 2);

    public static (int X, int Z) CellOf(Match match, Vector3 point)
    {
        Assert.True(match.BuildGrid.TryCellAt(point, out int x, out int z));
        return (x, z);
    }
}
