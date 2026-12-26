using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using Xunit;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Simulation.Tests.Tiers;

/// <summary>What a Side may build and make at its Tier.</summary>
public sealed class BuildRightsTests
{
    /// <summary>A building, a recipe, a kind of road and an upgrade, each refused by the Order that starts it until its Tier.</summary>
    [Fact]
    public void WhatAHigherTierOpensIsRefusedUntilThen()
    {
        Match match = TestColonies.Begin(tier: LongTiers.Outpost);
        EntityId weaver = match.AddBuilding(SideId.Cyan, new DefinitionId("weaver"), new Vector3(-8f, 0f, 0f));

        Assert.All(Start(), rejection => Assert.Equal(OrderRejection.NeedsTier, rejection));

        match.StageTier(SideId.Cyan, LongTiers.Town);
        Assert.All(Start(), rejection => Assert.NotEqual(OrderRejection.NeedsTier, rejection));

        OrderRejection[] Start() =>
        [
            TestMatches.Place(match, SideId.Cyan, new DefinitionId("steelworks"), new Vector3(-20f, 0f, 12f)).Rejection,
            TestTiers.Give(match, MatchOrder.SwitchRecipe(SideId.Cyan, weaver, new DefinitionId("weaver_clothes"))),
            TestTiers.Give(match, MatchOrder.PlaceRoad(SideId.Cyan, RoadKind.Paved, TestRoads.CellOf(match, new Vector3(0f, 0f, 20f)), TestRoads.CellOf(match, new Vector3(6f, 0f, 20f)))),
            TestTiers.Give(match, MatchOrder.MakeBigger(SideId.Cyan, weaver)),
        ];
    }

    /// <summary>The Clankers have fewer Units than others, and no Housing that says how many.</summary>
    [Fact]
    public void ASideMayHaveAsManyUnitsAsItsTierForItsFaction()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, tier: LongTiers.Settlement);

        Assert.Equal(match.Definitions.GetFaction(TestFactions.Clankers).Tiers[LongTiers.Settlement].UnitCap, TestTiers.SideAsSeenBy(match, SideId.Cyan).UnitCap);
    }

    /// <summary>The Clankers need power from the first minute, so they have it then; everyone else later.</summary>
    [Fact]
    public void AFactionMayHaveSomethingEarlierThanTheMode()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        DefinitionId generator = new("generator");
        var start = new SideProgress(LongTiers.Outpost);

        Assert.Equal(new Permission(LockReason.NeedsTier, LongTiers.Settlement), shipped.RightsOf(ShippedElarans.Id, TestColonies.Mode).Of(generator, start));
        Assert.True(shipped.RightsOf(TestFactions.Clankers, TestColonies.Mode).Of(generator, start).IsAllowed);
        Assert.True(shipped.RightsOf(ShippedElarans.Id).Of(generator, start).IsAllowed); // No Tiers in Short Combat.
    }
}
