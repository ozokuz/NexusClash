using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Watchtowers and Road Gates with somebody in them.</summary>
internal static class TestWatches
{
    public static readonly DefinitionId Watchtower = new("watchtower");
    public static readonly DefinitionId RoadGate = new("road_gate");

    /// <summary>A Worker appears beside <paramref name="building"/> and goes in.</summary>
    public static EntityId Man(Match match, EntityId building)
    {
        EntityId worker = TestColonies.WorkerBeside(match, building, new Vector3(0f, 0f, 2.5f));
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.Crew, [worker], building).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, building, [worker]), 15f));
        return worker;
    }

    /// <summary>A fighter of Orange, which doesn't walk about by itself.</summary>
    public static EntityId Enemy(Match match, Vector3 at) => match.SpawnUnit(SideId.Orange, FighterOf(match), at);

    public static DefinitionId FighterOf(Match match) => match.Definitions.Units.First(unit => unit is { Gathering: null, Hero: null, Weapon: not null }).Id;
}
