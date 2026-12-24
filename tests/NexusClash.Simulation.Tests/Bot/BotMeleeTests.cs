using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>A Bot whose Faction fights in melee: its fighters have no Magazine, so they are ready as soon as they are made.</summary>
public sealed class BotMeleeTests
{
    private const float MaxSeconds = 300f;

    [Fact]
    public void ItFillsItsReserveAndAttacksWithMeleeFightersAndNeverSendsThemToRearm()
    {
        MatchDefinitions potters = TestMelee.Definitions(TestPotters.Definitions());
        MatchDefinitions definitions = potters.With(
            units: [.. potters.Units.Select(unit => unit.Id == TestMelee.Swordsman ? unit with { BuildCost = potters.GetUnit(TestPotters.Bowman).BuildCost, BuildSeconds = 10f } : unit)],
            buildings: [.. potters.Buildings.Select(building => building.Id == TestPotters.Camp
                ? building with { Produces = [TestMelee.Swordsman, TestPotters.Mason, TestPotters.Digger, TestPotters.Cutter] }
                : building)]);
        Match match = TestPotters.OnGeneratedMap(4242, TestFactions.Clankers, TestPotters.Potters, 6f, definitions);
        MatchBot bot = new(SideId.Orange);
        MatchRunner runner = new(match, [bot], record: false);
        List<MatchOrder> orders = [];
        bool rearming = false;

        for (int tick = 0; tick < MaxSeconds * TickRate.TicksPerSecond && bot.LaunchCount == 0; tick++)
        {
            orders.AddRange(runner.Step().Applied.Select(applied => applied.Order));
            rearming |= match.Units.Any(unit => unit.Definition == TestMelee.Swordsman && unit.Weapon!.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo);
        }

        Assert.True(bot.LaunchCount > 0, $"The Bot launched no attack within {MaxSeconds} s.");
        Assert.NotEmpty(bot.ReserveUnits);
        Assert.All(bot.AttackGroup.Concat(bot.ReserveUnits), id => Assert.Equal(TestMelee.Swordsman, match.GetUnit(id).Definition));
        Assert.DoesNotContain(orders, order => order.Kind == MatchOrderKind.Rearm);
        Assert.False(rearming);

        EntityId swordsman = bot.ReserveUnits[0];
        Assert.Equal(OrderRejection.CannotRearm, TestOrders.For(match, MatchOrderKind.Rearm, [swordsman]).Rejection);
    }
}
