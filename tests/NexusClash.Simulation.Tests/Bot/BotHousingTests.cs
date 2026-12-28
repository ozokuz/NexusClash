using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot plays a Faction whose Units arrive through Housing (<see cref="TestVillagers"/>): it adds Housing until its Faction's maximum.</summary>
public sealed class BotHousingTests
{
    private const float MaxSeconds = 300f;

    [Fact]
    public void TheBotAddsHousingBeforeItRunsOutOfRoomAndGrowsToItsFactionsMaximum()
    {
        Match match = TestVillagers.OnGeneratedMap(inOpenCountry: true);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        bool builtWithRoomLeft = false;
        int mostCottages = 0;

        for (int tick = 0; tick < MaxSeconds * TickRate.TicksPerSecond && match.UnitCountOf(SideId.Cyan) < TestVillagers.MaxUnits; tick++)
        {
            runner.Step();
            int cottages = match.Buildings.Count(building => building.Definition == TestVillagers.Cottage);
            builtWithRoomLeft |= cottages > mostCottages && match.UnitCountOf(SideId.Cyan) < match.UnitCapOf(SideId.Cyan);
            mostCottages = System.Math.Max(mostCottages, cottages);
        }

        Assert.Equal(TestVillagers.MaxUnits, match.UnitCountOf(SideId.Cyan));
        Assert.True(builtWithRoomLeft);

        // One Longhouse (3) and three Cottages (2 each) house the maximum of 8: it builds no more than that.
        runner.Run(60 * TickRate.TicksPerSecond);
        Assert.Equal(3, match.Buildings.Count(building => building.Definition == TestVillagers.Cottage));
    }
}
