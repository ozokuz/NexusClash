using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer sees of Skitch the Taxman's abilities, on the Host and over LAN.</summary>
public sealed class SkitchViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);
    private static readonly LayTrap _trap = ShippedDefinitions.Effect<LayTrap>(ShippedHeroes.Skitch);

    /// <summary>What <paramref name="viewer"/> is told now and of <paramref name="events"/>; a Guest gets just the same.</summary>
    private static (MatchView View, IReadOnlyList<TickEvent> Events) Told(Match match, Viewer viewer, IReadOnlyList<TickEvent>? events = null)
    {
        MatchView view = Observer.Observe(match, viewer);
        IReadOnlyList<TickEvent> known = Observer.FilterEvents(events ?? [], null, view);
        var sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, known));
        Assert.Equal(view with { Fog = null }, sent.View);
        Assert.Equal(known, sent.Events);
        Assert.Equal(known, Observer.FilterEvents(events ?? [], null, match, viewer));
        return (sent.View, sent.Events);
    }

    [Fact]
    public void ATrapIsItsTeamsSecretUntilItGoesOffInTheEnemysSight()
    {
        // Without fog Orange sees all of the ground, and Skitch as he lays it.
        Match match = CinderhoardStage.OnFlatGround();
        EntityId skitch = CinderhoardStage.Unit(match, ShippedHeroes.Skitch, 0f);
        match.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, skitch, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f), default), default);
        TickEvent[] cast = [.. match.Step().Events.OfType<AbilityCast>()];
        Assert.Single(cast);

        foreach (Viewer viewer in new[] { _cyan, Viewer.Spectator })
        {
            (MatchView view, IReadOnlyList<TickEvent> events) = Told(match, viewer, cast);
            Assert.InRange(Assert.Single(view.Areas).SecondsUntilReady, _trap.ArmSeconds - 0.1f, _trap.ArmSeconds);
            Assert.Single(events);
        }

        (MatchView enemys, IReadOnlyList<TickEvent> told) = Told(match, _orange, cast);
        Assert.Empty(enemys.Areas);
        Assert.Empty(told);

        CinderhoardStage.Seconds(match, _trap.ArmSeconds);
        Assert.Equal(0f, Assert.Single(Told(match, _cyan).View.Areas).SecondsUntilReady);
        EntityId victim = CinderhoardStage.Unit(match, ShippedCinderhoard.Spearling, 5.5f, 0f, SideId.Orange);
        TickEvent[] blast = [.. CinderhoardStage.Events(match, 0.1f).OfType<AbilityBlast>()];
        (enemys, told) = Told(match, _orange, blast);
        Assert.Single(told);
        Assert.True(enemys.TryGetUnit(victim, out UnitView hit) && hit.Conditions.HasFlag(UnitConditionFlags.Stunned));
    }

    [Fact]
    public void ArmourShowsToEveryoneAndHisHitBonusAndDiscountToHisSideAlone()
    {
        Match match = CinderhoardStage.OnFlatGround();
        EntityId skitch = CinderhoardStage.Unit(match, ShippedHeroes.Skitch, 0f);
        EntityId cave = CinderhoardStage.Building(match, ShippedCinderhoard.DrillCave, 4f);
        EntityId pit = CinderhoardStage.Building(match, ShippedCinderhoard.MeltingPit, 0f, 4f, SideId.Orange);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 100));
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, skitch, AbilitySlot.SecondCombat, default, default, choice: 1)).Succeeded);
        int hp = match.GetBuilding(pit).Hp;
        TestOrders.For(match, MatchOrderKind.Attack, [skitch], pit);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(pit).Hp < hp, 5f));

        SpendForArmour forTheHoard = ShippedDefinitions.Effect<SpendForArmour>(ShippedHeroes.Skitch);
        float share = ShippedDefinitions.Unit(ShippedHeroes.Skitch).Hero!.AbilityIn(AbilitySlot.SecondCombat)!.Choices[0];
        MatchView mine = Told(match, _cyan).View;
        MatchView theirs = Told(match, _orange).View;
        Assert.All(new[] { mine, theirs }, view => Assert.Equal((int)(100 * share * forTheHoard.ArmourPerHoard), view.Units.Single(unit => unit.Id == skitch).Armour)); // For him alone.
        Assert.Equal(ShippedDefinitions.Effect<GrowingHits>(ShippedHeroes.Skitch).BonusPerHit, mine.Units.Single(unit => unit.Id == skitch).Detail!.Hero!.HitBonus);
        Assert.Equal(ShippedDefinitions.Effect<CheaperRetraining>(ShippedHeroes.Skitch).Discount, mine.Buildings.Single(building => building.Id == cave).Detail!.RetrainDiscount);
        Assert.Null(theirs.Units.Single(unit => unit.Id == skitch).Detail);
        Assert.Null(theirs.Buildings.Single(building => building.Id == cave).Detail);
    }
}
