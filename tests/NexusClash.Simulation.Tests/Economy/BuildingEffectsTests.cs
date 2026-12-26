using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The list of what affects a player's buildings, from what that player is sent.</summary>
public sealed class BuildingEffectsTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    [Fact]
    public void AStrikeIsListedAtItsBuildingFromItsNoticeToItsEndAndOnlyForItsOwner()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestSchemes.Give(match, SideId.Cyan, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, factory));

        BuildingEffect coming = Assert.Single(EffectsOn(match, SideId.Orange));
        Assert.Equal((TestSchemes.Stop, true), (coming.Source, coming.IsComing));
        Assert.Equal([factory], coming.Buildings);
        Assert.Equal(match.GetBuilding(factory).Position, coming.Place);

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds + 1);
        BuildingEffect working = Assert.Single(EffectsOn(match, SideId.Orange));
        Assert.False(working.IsComing);
        Assert.Equal(TestSchemes.StopSeconds - 1, working.SecondsLeft!.Value, 0.2f);
        Assert.Empty(EffectsOn(match, SideId.Cyan));
        Assert.Empty(EffectsOn(match, SideId.Lime));

        TestLand.RunSeconds(match, TestSchemes.StopSeconds);
        Assert.Empty(EffectsOn(match, SideId.Orange));
    }

    /// <summary>The victim is sent the card, as its Tell stands at the HQ for it to find. The list must not find it for the player.</summary>
    [Fact]
    public void ASearchOfTheHqIsNotListed()
    {
        Match match = TestLateSchemes.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, _spot);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Search, SideId.Orange));

        Assert.Single(TestDeals.Seen(match, SideId.Orange).Cards);
        Assert.Empty(EffectsOn(match, SideId.Orange));

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds + 1);
        Assert.Empty(EffectsOn(match, SideId.Orange));
    }

    /// <summary>A gate is for its victims to find on the Map too, and is listed once they have.</summary>
    [Fact]
    public void AGateIsListedForWhoeverPaysThereOnceItIsFoundAndWhatEndsFirstComesFirst()
    {
        Match match = TestLateSchemes.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(-18f, 0f, 0f));
        EntityId far = TestSchemes.Factory(match, SideId.Orange, new Vector3(18f, 0f, 0f));
        EntityId near = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(-10f, 0f, 0f));
        Vector3 gate = new(4f, 0f, 0f);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, gate));
        TestLand.RunSeconds(match, 2);
        Assert.Empty(EffectsOn(match, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Orange));
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Party, SideId.Orange));

        IReadOnlyList<BuildingEffect> effects = EffectsOn(match, SideId.Orange);
        Assert.Equal([TestLateSchemes.Gate, TestLateSchemes.Party], effects.Select(effect => effect.Source));
        Assert.Equal((gate, 1), (effects[0].Place, effects[0].Tolled));
        Assert.Equal([far, near], effects[1].Buildings);
        Assert.Empty(EffectsOn(match, SideId.Lime));
    }

    /// <summary>Until it hits, a shock is a forecast and no effect. The Covers are one line, and a covered building isn't among those it slows.</summary>
    [Fact]
    public void AShockIsListedAtTheBuildingsItSlowsAndCoversTogether()
    {
        Match match = TestShocks.OnFlatGround();
        EntityId open = TestShocks.Factory(match, SideId.Orange, _spot);
        EntityId covered = TestShocks.Factory(match, SideId.Orange, -_spot);
        EntityId also = TestShocks.Factory(match, SideId.Orange, new Vector3(-8f, 0f, 8f));
        TestShocks.RunTo(match, TestShocks.FirstAt - TestShocks.Notice + 1);
        Assert.Empty(EffectsOn(match, SideId.Orange));
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(ore: 50));
        Assert.Equal(OrderRejection.None, TestShocks.Cover(match, SideId.Orange, covered));
        Assert.Equal(OrderRejection.None, TestShocks.Cover(match, SideId.Orange, also));

        TestShocks.RunTo(match, TestShocks.FirstAt + 1);

        IReadOnlyList<BuildingEffect> effects = EffectsOn(match, SideId.Orange);
        Assert.Equal(2, effects.Count);
        BuildingEffect shock = Assert.Single(effects, effect => effect.IsShock);
        Assert.Equal((TestShocks.Rain, TestShocks.Stay - 1), (shock.Source, (int)System.MathF.Round(shock.SecondsLeft!.Value)));
        Assert.Equal([open], shock.Buildings);
        Assert.Equal([covered, also], Assert.Single(effects, effect => !effect.IsShock).Buildings);
        Assert.Empty(EffectsOn(match, SideId.Lime));
    }

    private static IReadOnlyList<BuildingEffect> EffectsOn(Match match, SideId side) =>
        BuildingEffects.Of(TestDeals.Seen(match, side), match.Definitions, match.Settings, [side]);
}
