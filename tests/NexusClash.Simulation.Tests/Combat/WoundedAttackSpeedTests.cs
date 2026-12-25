using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>A Unit that attacks faster the more HP it has lost (<see cref="WeaponRecord.WoundedAttackSpeed"/>).</summary>
public sealed class WoundedAttackSpeedTests
{
    /// <summary>A Brawler with 100 HP strikes once a second unhurt and up to 1.5 times as often as its HP falls.</summary>
    [Theory]
    [InlineData(0, 12)]
    [InlineData(50, 15)]
    [InlineData(99, 18)]
    public void ItStrikesFasterTheMoreItIsHurt(int damage, int hitsInTwelveSeconds)
    {
        Match match = TestSwearers.OnFlatGround();
        EntityId brawler = match.SpawnUnit(SideId.Cyan, TestSwearers.Brawler, new Vector3(-6f, 0f, -10f));
        EntityId target = match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(-1f, 0f, -10f));
        if (damage > 0)
        {
            TestDamage.Deal(match, brawler, damage);
        }

        TestOrders.For(match, MatchOrderKind.Attack, [brawler], target);
        int hits = 0;
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(target).Hp < match.GetBuilding(target).MaxHp, 10f));
        for (int i = 0; i < 12 * TickRate.TicksPerSecond; i++)
        {
            hits += ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().Count(hit => hit.Target == target);
        }

        Assert.InRange(hits, hitsInTwelveSeconds - 1, hitsInTwelveSeconds + 1);
    }
}
