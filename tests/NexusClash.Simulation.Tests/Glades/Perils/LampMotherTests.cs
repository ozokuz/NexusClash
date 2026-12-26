using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The Lamp Mother: a clock that walks, and goes after what one takes out of her nest.</summary>
public sealed class LampMotherTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private const string Mother = "lamp_mother";

    /// <summary>On so small a Map she would be there before the eggs are.</summary>
    private const string Slow = "units.lamp_mother.Speed=1";

    /// <summary>She comes in when her clock runs out, and nobody gets through the lane until a Weather cycle later or until she is dead.</summary>
    [Fact]
    public void NobodyAnswersAndSheStandsInTheLane()
    {
        Match match = TestPerils.Opened(Mother);
        UnitState mother = TestPerils.TheOnly(match, Mother);
        Assert.True(Vector3.Distance(mother.Position, TestGlades.Middle) > 20f);
        EntityId late = TestGlades.Workers(match, Cyan, 1)[0];
        Assert.True(CanWalkIn(match, late));

        TestPerils.WaitForClock(match);
        Assert.InRange(Vector3.Distance(mother.Position, TestGlades.Middle), 0f, 6.9f);
        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond);
        Assert.InRange(match.Glades[0].Cuts.Min(cut => Vector3.Distance(mother.Position, match.Glades[0].Screen.CenterOf(cut))), 0f, 2f);
        Assert.True(TestGlades.Seen(match).ShutSeconds > 60f);
        Assert.False(CanWalkIn(match, late));

        match.StageHurt(mother.Id, 1);
        Attack(match, match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Middle + new Vector3(0f, 0f, 2f)), mother.Id);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(mother.Id, out _), 20f));
        TestMatches.RunTicks(match, 2);
        Assert.True(CanWalkIn(match, late));
        Assert.Contains(match.Buildings, building => building.Side == Cyan && building.Definition.Value == "mother_lamp");
    }

    /// <summary>A crew that stays until she is back has her as a guard against everybody but its Team; its bar alone is no answer.</summary>
    [Fact]
    public void WarmEggsMakeHerGuardTheGladeForThatSide()
    {
        Match match = TestPerils.Opened(Mother);
        TestPerils.Begin(match, "warm", 2, TestPerils.Coal, 10);
        TestMatches.RunTicks(match, 30 * TickRate.TicksPerSecond);
        Assert.Empty(TestPerils.Inside(match).Answers);

        TestPerils.WaitForClock(match);
        Assert.Equal("warm", Assert.Single(TestPerils.Inside(match).Answers).Choice.Value);
        Assert.Equal(0f, TestGlades.Seen(match).ShutSeconds);
        UnitState mother = TestPerils.TheOnly(match, Mother);
        UnitState friend = match.GetUnit(match.SpawnUnit(Cyan, TestPerils.Guard, mother.Position + new Vector3(3f, 0f, 1f)));
        UnitState stranger = match.GetUnit(match.SpawnUnit(Orange, TestColonies.WorkerOf(match), mother.Position + new Vector3(3f, 0f, -1f)));
        (int friendHp, int strangerHp) = (friend.Hp, stranger.Hp);
        TestMatches.RunTicks(match, 6 * TickRate.TicksPerSecond);
        Assert.True(stranger.Hp < strangerHp);
        Assert.Equal(friendHp, friend.Hp);
    }

    /// <summary>Eggs are carried home one by one and slowly. At home they are Meat or a Lampling, and she comes for those that are left, also after a Keyframe.</summary>
    [Fact]
    public void SheFollowsTheEggsHome()
    {
        Match match = TestPerils.Opened(Mother, changes: Slow);
        (_, EntityId[] crew) = TestPerils.Begin(match, "take_eggs", 3);
        EntityId hq = TestColonies.HqOf(match);
        TestPerils.WaitForAnswer(match, "take_eggs", 60f);
        Assert.Equal(5, TestPerils.Burdens(match).Count);
        Assert.True(TestMatches.RunUntil(match, () => TestPerils.Burdens(match).Any(egg => crew.Contains(egg.Carrier)), 20f));
        Assert.True(TestMatches.RunUntil(match, () => TestPerils.Burdens(match).Any(egg => egg.At == hq), 60f));

        EntityId first = TestPerils.Burdens(match).First(egg => egg.At == hq).Id;
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, Orange, MatchOrder.UseBurden(Orange, first)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.UseBurden(Cyan, first)).Rejection);
        Assert.DoesNotContain(TestPerils.Burdens(match), egg => egg.Id == first);
        Assert.Null(match.FindGoodsError());

        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestPerils.Closed(Mother, changes: Slow), each => TestMatches.RunTicks(each, 30 * TickRate.TicksPerSecond));
        int before = restored.GetBuilding(hq).Hp;
        Assert.True(TestMatches.RunUntil(restored, () => restored.GetBuilding(hq).Hp < before, 120f));
    }

    /// <summary>Whoever tries to have an egg carried to a building out there learns nothing about whether it exists.</summary>
    [Fact]
    public void AnEggGoesToNoBuildingNobodyHasSeen()
    {
        Match match = TestPerils.Opened(Mother, fogOfWar: true, changes: Slow);
        EntityId hidden = match.AddBuilding(Orange, match.FactionOf(Orange).Hq, new Vector3(26f, 0f, 26f));
        (_, EntityId[] crew) = TestPerils.Begin(match, "take_eggs", 3);
        TestPerils.WaitForAnswer(match, "take_eggs", 60f);
        Assert.False(match.Fog.HasDiscovered(Cyan, hidden));
        EntityId egg = TestPerils.Burdens(match)[0].Id;
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [crew[0]], egg, new EntityId(987654))).Rejection);
        Assert.Equal(OrderRejection.InvalidOrder, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [crew[0]], egg, hidden)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.CarryBurden(Cyan, [crew[0]], egg)).Rejection);
    }

    /// <summary>An egg at a rival's gate is that rival's trouble: she strikes there until she has it back.</summary>
    [Fact]
    public void AnEggAtARivalsGateBringsHerThere()
    {
        Match match = TestPerils.Opened(Mother, changes: Slow);
        BuildingState gate = match.Buildings.Single(building => building.Side == Orange);
        TestPerils.Begin(match, "leave_one", 1);
        int before = gate.Hp;
        Assert.True(TestMatches.RunUntil(match, () => gate.Hp < before, 180f));
        Assert.Equal(gate.Id, Assert.Single(TestPerils.Burdens(match)).At);
        Assert.True(TestMatches.RunUntil(match, () => TestPerils.Burdens(match).Count == 0, 60f));
    }

    private static void Attack(Match match, EntityId attacker, EntityId target) =>
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, [attacker], target)).Succeeded);

    private static bool CanWalkIn(Match match, EntityId unit) => match.TryValidateDestination(unit, TestGlades.Middle + new Vector3(-3f, 0f, 0f), out _, out _);
}
