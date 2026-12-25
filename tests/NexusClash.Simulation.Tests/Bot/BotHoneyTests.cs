using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Bot of a Faction that gathers around any Deposit and can pay for its arrivals: the test-only Keepers.</summary>
public sealed class BotHoneyTests
{
    [Fact]
    public void ItPutsAPressByADepositAndStaffsItAndTakesItDownOnceTheDepositIsGone()
    {
        Match match = TestKeepers.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(wood: 200, ore: 50, honey: 20));
        match.AddBuilding(SideId.Cyan, TestKeepers.Hall, new Vector3(-12f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(16f, 0f, 16f));
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(-4f, 0f, 0f), 200);
        for (int i = 0; i < 4; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestKeepers.Keeper, new Vector3(-8f, 0f, -4f + (2f * i)));
        }

        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);
        runner.Run(40 * TickRate.TicksPerSecond);

        BuildingState press = Assert.Single(match.Buildings, building => building.Definition == TestKeepers.Press);
        Assert.Contains(match.Units, unit => unit.Gathering?.Station == press.Id);
        Assert.Equal(200, match.GetDeposit(deposit).RemainingYield);

        match.ExtractFromDeposit(deposit, 200);
        runner.Run(15 * TickRate.TicksPerSecond);
        Assert.DoesNotContain(match.Buildings, building => building.Definition == TestKeepers.Press);
    }

    [Fact]
    public void ItStopsPayingWhileHoneyIsShortAndStartsAgainWithTwiceTheReserve()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId hall = match.AddBuilding(SideId.Cyan, TestKeepers.Hall, new Vector3(-12f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(16f, 0f, 16f));
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);

        List<bool> pays = [];
        foreach (int honey in new[] { 30, 9, 19, 20, 10 })
        {
            TestMatches.SetGoods(match, SideId.Cyan, TestKeepers.Goods(honey: honey));
            runner.Run(2 * TickRate.TicksPerSecond);
            pays.Add(match.GetBuilding(hall).Arrivals!.PaysByItself);
        }

        Assert.Equal([true, false, false, true, true], pays);
    }
}
