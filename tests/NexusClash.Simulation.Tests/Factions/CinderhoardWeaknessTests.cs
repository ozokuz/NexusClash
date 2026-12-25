using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What the Cinderhoard are weak to, by the shipped numbers: an enemy who attacks just after they spent their Hoard.</summary>
public sealed class CinderhoardWeaknessTests
{
    private static readonly Vector3 _spearlings = new(0f, 0f, -4f);
    private static readonly Vector3 _guards = new(0f, 0f, 4f);

    [Fact]
    public void TheyWinAFightWithTheirHoardThatTheyLoseRightAfterSpendingIt()
    {
        Assert.True(BeatThreeGuards(spendFirst: false));
        Assert.False(BeatThreeGuards(spendFirst: true));
    }

    /// <summary>Whether four Spearlings, who cost less Metal than three Guards, beat them with a full Hoard, or after it paid for a second HQ and a Warren Hole.</summary>
    private static bool BeatThreeGuards(bool spendFirst)
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, ShippedElarans.Id);
        HoardRecord rule = match.FactionOf(SideId.Cyan).Hoard!;
        DefinitionId[] purchases = [ShippedCinderhoard.Hq, ShippedCinderhoard.WarrenHole];
        int wood = purchases.Sum(building => match.Definitions.GetBuilding(building).Cost[ShippedGoods.Wood]);
        int ore = purchases.Sum(building => match.Definitions.GetBuilding(building).Cost[ShippedGoods.Ore]);
        int spare = System.Math.Max(0, (rule.MaxLevel * rule.WeightPerLevel) - wood - ore);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: wood + spare, ore: ore));
        if (spendFirst)
        {
            Assert.True(TestMatches.Place(match, SideId.Cyan, purchases[0], new Vector3(-14f, 0f, 0f)).Succeeded);
            Assert.True(TestMatches.Place(match, SideId.Cyan, purchases[1], new Vector3(-14f, 0f, 8f)).Succeeded);
        }

        EntityId[] spearlings = [.. Enumerable.Range(0, 4).Select(i => match.SpawnUnit(SideId.Cyan, ShippedCinderhoard.Spearling, _spearlings + new Vector3(i - 1.5f, 0f, 0f)))];
        EntityId[] guards = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Orange, ShippedElarans.Guard, _guards + new Vector3(i - 1f, 0f, 0f)))];
        TestOrders.Move(match, spearlings, _guards, MatchOrderKind.AttackMove);
        TestOrders.Move(match, guards, _spearlings, MatchOrderKind.AttackMove);
        Assert.True(TestMatches.RunUntil(match, () => IsBeaten(match, spearlings) || IsBeaten(match, guards), 60f));
        return IsBeaten(match, guards);
    }

    private static bool IsBeaten(Match match, EntityId[] units) => !units.Any(unit => match.TryGetUnit(unit, out UnitState state) && state.IsAlive);
}
