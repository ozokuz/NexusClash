using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The levy (<see cref="ArmWorkers"/>): Workers at home are fighters for a while and then have their work back.</summary>
public sealed class LevyTests
{
    [Fact]
    public void WorkersAtHomeFightForAWhileAndThenGoBackToTheirWork()
    {
        Match match = Begin(null);
        EntityId mill = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-14f, 0f, 8f));
        EntityId[] crew = TestColonies.Crew(match, mill);
        EntityId idle = TestColonies.WorkersOf(match).Except(crew).First();
        EntityId far = match.SpawnUnit(SideId.Cyan, match.GetUnit(idle).Definition, new Vector3(28f, 0f, 28f));
        UnitState hurt = match.GetUnit(idle);
        hurt.TakeDamage(hurt.MaxHp / 2);
        float share = (float)hurt.Hp / hurt.MaxHp;

        Assert.True(Call(match).Succeeded);

        Assert.All(crew.Append(idle), id => Assert.True(match.GetUnit(id) is { Weapon: not null, Gathering: null, Inside.IsNone: true }));
        Assert.Equal(share, (float)hurt.Hp / hurt.MaxHp, 0.02f);
        Assert.NotNull(match.GetUnit(far).Gathering);
        Assert.Equal(OrderRejection.AlreadyRushed, Call(match).Rejection);

        int seconds = match.SecondsOfLevy(SideId.Cyan)!.Value;
        TestMatches.RunTicks(match, (seconds + 1) * TickRate.TicksPerSecond);
        Assert.Null(match.SecondsOfLevy(SideId.Cyan));
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, mill, crew), 30f));
        Assert.NotNull(hurt.Gathering);
    }

    /// <summary>Whoever plays it, and whatever Faction comes, its Workers have something to fight as.</summary>
    [Fact]
    public void EveryFactionHasAFighterForItsWorkers()
    {
        foreach (FactionRecord faction in Begin(null).Definitions.Factions)
        {
            Match match = Begin(faction.Id.Value);
            foreach (EntityId worker in TestColonies.WorkersOf(match))
            {
                Assert.True(match.BasicFighterOf(SideId.Cyan, match.GetUnit(worker).Definition) != null, $"Workers of {faction.Id} have nobody to fight as.");
            }
        }
    }

    private static OrderOutcome Call(Match match) => TestMatches.Order(match, SideId.Cyan, MatchOrder.CallLevy(SideId.Cyan));

    private static Match Begin(string? faction)
    {
        Match match = TestColonies.Begin(faction is null ? null : new DefinitionId(faction));
        match.StageTechnologies(SideId.Cyan, new DefinitionId("citizen_levy"));
        return match;
    }
}
