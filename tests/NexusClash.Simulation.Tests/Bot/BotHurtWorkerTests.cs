using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>A hurt Worker takes no Orders.</summary>
public sealed class BotHurtWorkerTests
{
    /// <summary>Robots have no beds, so a hurt one stays where it is. A Bot that asks the one beside the site again and again never asks the others.</summary>
    [Fact]
    public void AHealthyWorkerBuildsWhereTheNearestOneIsHurt()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, haulers: null);
        ScenarioStaging.SetGoods(match, SideId.Cyan, [new(new("wood"), 100), new(new("stone"), 100), new(new("planks"), 100), new(new("ore"), 100)]);
        EntityId site = ScenarioStaging.AddNearHq(match, SideId.Cyan, new DefinitionId("sawmill"), finished: false, reach: 11f);
        EntityId hurt = TestColonies.WorkerBeside(match, site, new Vector3(4f, 0f, 0f));
        match.StageHurt(hurt, 1);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);

        FieldBotStage.Until(runner, () => IsBuilt() || match.Units.All(unit => unit.Id != hurt || unit.Hurt == null), 90f);

        Assert.True(IsBuilt(), "Nobody builds there as long as the hurt one is about.");

        bool IsBuilt() => match.Units.Any(unit => unit.Builder is { Phase: BuilderPhase.Building } builder && builder.ConstructionSite == site);
    }
}
