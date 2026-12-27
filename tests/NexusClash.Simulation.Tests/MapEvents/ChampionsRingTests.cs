using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.MapEvents;

/// <summary>The Champions' Ring: Heroes settle something among themselves, and none of them dies of it.</summary>
public sealed class ChampionsRingTests
{
    private static readonly LastInRing _ring = new(Radius: 5f, RingSeconds: 60, LeastSeconds: 10, WinRenown: 2, StayRenown: 1, SilentSeconds: 60, GraceSeconds: 4, ThrownBy: 2.5f);

    [Fact]
    public void TheLastOneInTheRingWinsAndTheBeatenOneIsThrownOutAlive()
    {
        Match match = Open();
        EntityId winner = HeroOf(match, SideId.Cyan, -1f);
        EntityId beaten = HeroOf(match, SideId.Orange, 1f);
        EntityId[] army = TestLongEvents.Units(match, SideId.Orange, 6, TestLongEvents.Middle + new Vector3(-3f, 0f, -2f), TestLongEvents.Guard);
        TestLongEvents.Run(match, 0.5f);
        int whole = match.GetUnit(winner).Hp;
        Assert.False(TestOrders.For(match, MatchOrderKind.Attack, army, winner).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.CurrentEvent?.Contest == null, 59f), $"{match.GetUnit(winner).Hp} against {match.GetUnit(beaten).Hp}.");

        TestLongEvents.Run(match, 1f);
        Assert.True(match.GetUnit(beaten).IsAlive);
        Assert.True(match.GetUnit(beaten).Conditions.IsSilenced);
        Assert.True(Vector3.Distance(match.GetUnit(beaten).Position, TestLongEvents.Middle) > 5f);
        Assert.True(match.GetUnit(winner).Hp < whole);
        Assert.Equal((2, 1), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
    }

    [Fact]
    public void WhoeverRingsTheBellIsOutUnhurtAndHasNothing()
    {
        Match match = Open();
        HeroOf(match, SideId.Cyan, -4f);
        EntityId leaves = HeroOf(match, SideId.Orange, 4f);
        TestLongEvents.Run(match, 0.2f);
        Assert.Equal(OrderRejection.None, TestLongEvents.Choose(match, SideId.Orange, LastInRing.RingBell));
        Assert.Equal(OrderRejection.NobodyThere, TestLongEvents.Choose(match, SideId.Orange, LastInRing.RingBell));
        TestLongEvents.Run(match, 11f);
        Assert.Null(match.CurrentEvent?.Contest);
        Assert.Equal((2, 0), (match.RenownOf(SideId.Cyan), match.RenownOf(SideId.Orange)));
        Assert.False(match.GetUnit(leaves).Conditions.IsSilenced);
    }

    [Fact]
    public void AMagnetOutsideDragsNobodyOutOfTheRing()
    {
        Match match = Open();
        HeroOf(match, SideId.Cyan, -4f);
        EntityId puller = match.SpawnUnit(SideId.Orange, TestLongEvents.Puller, TestLongEvents.Middle + new Vector3(-7f, 0f, 0f));
        TestLongEvents.Run(match, 0.2f);
        Assert.Equal(OrderRejection.NothingToAffect, TestHeroes.Cast(match, puller, AbilitySlot.FirstCombat).Rejection);
        TestLongEvents.Units(match, SideId.Cyan, 1, TestLongEvents.Middle + new Vector3(-10f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestHeroes.Cast(match, puller, AbilitySlot.FirstCombat).Rejection);
    }

    [Fact]
    public void AHeroInTheRingFallsWithItsSide()
    {
        Match match = Open();
        HeroOf(match, SideId.Orange, 4f);
        EntityId fallen = HeroOf(match, SideId.Cyan, -4f);
        TestLongEvents.Run(match, 0.2f);
        TestTiers.Destroy(match, match.StartingHqOf(SideId.Cyan));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.IsDefeated(SideId.Cyan));
        Assert.DoesNotContain(match.Units, unit => unit.Id == fallen && unit.IsAlive);
    }

    private static Match Open() => TestLongEvents.Open(TestLongEvents.Of(_ring));

    private static EntityId HeroOf(Match match, SideId side, float aside)
    {
        EntityId hero = match.SpawnUnit(side, ShippedHeroes.Maren, TestLongEvents.Middle + new Vector3(aside, 0f, 0f));
        if (side == SideId.Orange)
        {
            match.StageHurt(hero, match.GetUnit(hero).Hp / 3);
        }

        return hero;
    }
}
