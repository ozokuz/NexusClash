using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MovingFill;

/// <summary>The shock of the Restless Dunes: a building of everybody closes for a while, and Claims are sold.</summary>
public sealed class ShiftingSandTests
{
    private static readonly DefinitionId _economy = new("short_economy");

    [Fact]
    public void OneBuildingOfEverybodyClosesForAWhileAndClaimsAreSold()
    {
        Match match = StandardMatches.Create(
            4242, MatchFormat.FreeForAllThree, [ShippedElarans.Id, ShippedElarans.Id, ShippedElarans.Id], environment: TestColonies.RestlessDunes, mode: _economy,
            change: whole => whole.With(modes: [.. whole.Modes.Select(mode => mode.Id == _economy ? mode with { Economy = mode.Economy! with
            {
                Shocks = mode.Economy.Shocks! with { Times = mode.Economy.Shocks.Times with { FirstAtSeconds = 90, NoticeSeconds = 15 } },
                Patents = mode.Economy.Patents! with { Lots = [new LotRecord(3000, LotKind.Patent)] },
            } } : mode)]));
        SideId[] sides = [SideId.Cyan, SideId.Orange, SideId.Lime];
        BuildingRecord station = match.Definitions.Buildings.First(building => building.StationGood != null && match.FactionOf(SideId.Cyan).Buildings.Contains(building.Id));
        foreach (SideId side in sides)
        {
            match.AddBuilding(side, station.Id, match.HqPlaceOf(side) * 0.8f);
        }

        while (match.Shock == null)
        {
            match.Step();
        }

        BuildingState[] closed = [.. match.Buildings.Where(building => building.Works.IsClosed)];
        Assert.Equal(sides, closed.Select(building => building.Side).Order());
        match.Step();
        Assert.Equal(LotKind.Claim, match.AuctionHouse!.Current?.Kind);
        for (int i = 0; i < 95 * TickRate.TicksPerSecond; i++)
        {
            match.Step();
        }

        Assert.All(closed, building => Assert.True(building.IsOperational && !building.Works.IsClosed));
    }
}
