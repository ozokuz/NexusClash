using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What has to hold for every Glade as it is shipped (<see cref="ShippedGlades.Check"/>), when its clock runs out. Each kind of answer has a class of its own, as they take long and classes run side by side.</summary>
public sealed class ShippedGladeClocksTests
{

    public static TheoryData<string> Long() => ShippedGlades.IdsIn(TestColonies.Mode);

    /// <summary>A hunt can wake a Glade that nobody opens before its clock runs out.</summary>
    [Theory]
    [MemberData(nameof(Long))]
    public void AClockRunsOutInAShutGladeAsWell(string id)
    {
        if (ShippedGlades.Of(TestColonies.Mode).Get(new DefinitionId(id)).Clock == null)
        {
            return;
        }

        Match match = TestPerils.Closed(id, fogOfWar: true);
        ((IEventHost)match).WakeGlade(new ContestResult([]), match.Glades[0].Danger);
        Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].HasClockRun, 800f));
        ShippedGlades.Check(match, () => TestPerils.Closed(id, fogOfWar: true), new DefinitionId("nobody"));
    }
}
