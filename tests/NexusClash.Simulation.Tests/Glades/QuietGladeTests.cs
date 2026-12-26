using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What the Choices of the Quiet Glades do to a colony, where that is more than Goods.</summary>
public sealed class QuietGladeTests
{
    private const SideId Cyan = SideId.Cyan;

    /// <summary>The baths are a comfort without anything on a shelf, as long as they are enough for the colony.</summary>
    [Fact]
    public void ABathhouseIsAComfortWhileItIsBigEnough()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("bathhouse"));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.Contains(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);

        DefinitionId worker = TestColonies.WorkerOf(match);
        for (int i = 0; i < 40; i++)
        {
            match.SpawnUnit(Cyan, worker, new(-28f + (i % 8), 0f, -20f + (i / 8)));
        }

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.DoesNotContain(match.MoodCausesOf(Cyan), cause => cause.Kind == MoodCauseKind.Baths);
    }

    [Fact]
    public void ASteamPipeMakesPowerWithoutAFire()
    {
        Match match = TestGlades.BeginWith(new("kettle_spring"));
        TestGlades.Answer(match, new("pipe"));
        BuildingState pipe = match.Buildings.Single(building => building.Definition == new DefinitionId("steam_pipe"));
        Assert.Equal((Cyan, true), (pipe.Side, match.MakesPower(pipe)));
    }
}
