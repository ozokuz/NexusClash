using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Buildings after a pattern (<see cref="StandardPatterns"/>): what the next of a type costs, and what a fault in one does to the others.</summary>
public sealed class StandardPatternTests
{
    private static readonly DefinitionId _glassworks = new("glassworks");
    private static readonly DefinitionId _instruments = new("instrument_maker");

    /// <summary>An Instrument Maker costs Planks, Stone and Metal. After two of them the Metal is paid in Planks, one Worker builds as three do, and what was paid is what comes back.</summary>
    [Fact]
    public void TheThirdOfATypeComesInPlainMaterialsFromAKit()
    {
        Match match = Begin();
        match.AddBuilding(SideId.Cyan, _instruments, new Vector3(0f, 0f, 16f));
        EntityId second = Place(match, new Vector3(8f, 0f, 16f));
        Assert.Equal(match.Definitions.GetBuilding(_instruments).Cost, match.BillOf(match.GetBuilding(second)));
        match.FinishConstruction(second);

        EntityId third = Place(match, new Vector3(16f, 0f, 16f));
        GoodAmounts bill = match.BillOf(match.GetBuilding(third));
        Assert.Equal(50, bill[TestColonies.Planks]);
        Assert.Equal(15, bill[TestColonies.Stone]);
        Assert.Equal(2, bill.Count);

        match.StageGoods(third, StoreRole.Site, bill);
        float alone = ProgressOf(match, third, 1);
        match.AddBuilding(SideId.Cyan, _glassworks, new Vector3(0f, 0f, -16f));
        EntityId usual = TestMatches.Place(match, SideId.Cyan, _glassworks, new Vector3(8f, 0f, -16f)).Created;
        match.StageGoods(usual, StoreRole.Site, match.BillOf(match.GetBuilding(usual)));
        Assert.True(alone > ProgressOf(match, usual, 1) * 1.5f);

        match.FinishConstruction(third);
        Assert.Equal(OrderRejection.None, TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, third).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(third, out _), 60f));
        Assert.Equal((int)(50 * match.Definitions.Rules.DeconstructRefundFraction), match.Piles.Where(pile => pile.Good == TestColonies.Planks).Sum(pile => pile.Amount));
        Assert.DoesNotContain(match.Piles, pile => pile.Good == new DefinitionId("metal"));
    }

    /// <summary>One that is badly damaged stops all of its type and no others, says which it is, and lets them go on when it is whole enough again or the last copy is gone. Types without a copy share no faults.</summary>
    [Fact]
    public void AFaultInOneStopsAllOfItsType()
    {
        Match match = Begin();
        EntityId first = match.AddBuilding(SideId.Cyan, _instruments, new Vector3(0f, 0f, 16f));
        EntityId second = match.AddBuilding(SideId.Cyan, _instruments, new Vector3(8f, 0f, 16f));
        EntityId other = match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(0f, 0f, -16f));
        foreach (EntityId crewed in new[] { first, other })
        {
            TestColonies.Crew(match, crewed);
        }

        match.GetBuilding(second).TakeDamage(match.GetBuilding(second).MaxHp * 3 / 4, 1f);
        TestResearch.Run(match, 2);
        Assert.True(match.WorkSpeedOf(match.GetBuilding(first)) > 0f);

        EntityId copy = Place(match, new Vector3(16f, 0f, 16f));
        match.FinishConstruction(copy);
        TestResearch.Run(match, 2);
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(first)));
        Assert.True(match.WorkSpeedOf(match.GetBuilding(other)) > 0f);
        Assert.Equal(ProductionBlock.FaultyPattern, match.GetBuilding(first).AutomaticFactory!.Block);
        Assert.Contains(match.WhyStopped(match.GetBuilding(first))!.Steps, step => step.Kind == ReasonKind.FaultyPattern && step.Other == second);

        match.GetBuilding(second).Repair(match.GetBuilding(second).MaxHp);
        TestResearch.Run(match, 2);
        Assert.True(match.WorkSpeedOf(match.GetBuilding(first)) > 0f);

        match.GetBuilding(second).TakeDamage(match.GetBuilding(second).MaxHp * 3 / 4, 1f);
        TestResearch.Run(match, 2);
        Assert.Equal(0f, match.WorkSpeedOf(match.GetBuilding(first)));
        TestResearch.Give(match, MatchOrder.DebugDestroy(SideId.Cyan, copy));
        TestResearch.Run(match, 2);
        Assert.True(match.WorkSpeedOf(match.GetBuilding(first)) > 0f);
    }

    private static Match Begin()
    {
        Match match = TestResearch.Begin([new() { Id = TestResearch.First, Knowledge = TestResearch.Knowledge, Effects = [new StandardPatterns([TestColonies.Planks, new("bricks"), TestColonies.Stone], Copies: 2, KitBuilders: 3, FaultPerMille: 333)] }], tier: LongTiers.Capital);
        match.StageTechnologies(SideId.Cyan, [TestResearch.First]);
        return match;
    }

    private static EntityId Place(Match match, Vector3 at)
    {
        OrderOutcome placed = TestMatches.Place(match, SideId.Cyan, _instruments, at);
        Assert.True(placed.Succeeded, placed.Rejection.ToString());
        return placed.Created;
    }

    private static float ProgressOf(Match match, EntityId site, int seconds)
    {
        EntityId worker = TestColonies.WorkerBeside(match, site, new Vector3(3.5f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], site).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(site).ConstructionElapsed > 0f, 10f));
        float before = match.GetBuilding(site).ConstructionElapsed;
        TestResearch.Run(match, seconds);
        return match.GetBuilding(site).ConstructionElapsed - before;
    }
}
