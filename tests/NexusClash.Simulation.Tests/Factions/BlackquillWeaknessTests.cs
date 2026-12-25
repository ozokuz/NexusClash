using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What the Blackquill are weak to, by the shipped numbers: guarded Stations, and an enemy who keeps the Stockpile empty.</summary>
public sealed class BlackquillWeaknessTests
{
    private const int Saved = 150;

    [Fact]
    public void GuardsAtAStationOrAnEmptyStockpileMakeStealingWorthless()
    {
        (int fromCareless, int left, int thieves) = RobAStationForAMinute(stock: Saved, guards: 0);
        Assert.Equal(3, thieves);
        Assert.Equal(Saved - left, fromCareless);
        // More than the thieves cost, so the comparison below means something.
        Assert.True(fromCareless > 3 * ShippedDefinitions.Retrain(ShippedBlackquill.BoardingSchool, ShippedBlackquill.Worker, ShippedBlackquill.Pilferer).Cost.Sum(paid => paid.Amount), $"{fromCareless} Wood from one who saves.");

        (int fromGuarded, int kept, int survivors) = RobAStationForAMinute(stock: Saved, guards: 2);
        Assert.Equal((0, Saved, 0), (fromGuarded, kept, survivors));

        (int fromSpender, _, _) = RobAStationForAMinute(stock: 5, guards: 0);
        Assert.True(fromSpender * 4 < fromCareless, $"{fromSpender} Wood from one who spends, {fromCareless} from one who saves.");
    }

    /// <summary>
    /// What three Pilferers bring home in a minute from a Wood Station whose Side has <paramref name="stock"/> Wood, with
    /// <paramref name="guards"/> loaded Combat robots beside it; what that Side has left, and how many thieves live.
    /// </summary>
    private static (int Stolen, int Left, int Thieves) RobAStationForAMinute(int stock, int guards)
    {
        Match match = BlackquillStage.OnFlatGround();
        EntityId station = BlackquillStage.Building(match, new DefinitionId("wood_station"), side: SideId.Orange);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: stock));
        for (int i = 0; i < guards; i++)
        {
            match.SetAmmo(BlackquillStage.Unit(match, TestMatches.CombatRobot, 3f, (i * 2f) - 1f, SideId.Orange), 40);
        }

        EntityId[] thieves = [.. Enumerable.Range(0, 3).Select(i => BlackquillStage.Unit(match, ShippedBlackquill.Pilferer, -14f, i - 1f))];
        Assert.True(TestOrders.For(match, MatchOrderKind.Steal, thieves, station).Succeeded);
        BlackquillStage.Seconds(match, 60f);

        int carried = match.Units.Sum(unit => unit.Stolen?.Amount ?? 0);
        return (BlackquillStage.Goods(match).Wood + carried, TestMatches.GoodsOf(match, SideId.Orange).Wood, BlackquillStage.Count(match, ShippedBlackquill.Pilferer));
    }
}
