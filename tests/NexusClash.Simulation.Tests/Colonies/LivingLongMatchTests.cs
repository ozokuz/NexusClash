using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>The stage the profiler measures people with: everything it is there to measure has to be at work in it.</summary>
[Trait("Category", "Soak")]
public sealed class LivingLongMatchTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("forest_world")]
    [InlineData("mineral_planet")]
    public void EverythingPeopleBringIsAtWork(string world)
    {
        StagedMatch stage = LivingLongMatch.Declare(StageScenarios.DefaultSeed, new DefinitionId(world), WeatherPhase.Calm, 150f).Build();
        Match match = stage.Match;
        (int patients, int cured, int meals, int sheltered, int bought, int away) = (0, 0, 0, 0, 0, 0);
        HashSet<EntityId> wereHurt = [];
        stage.RunFor(280f, _ =>
        {
            if (match.Tick % 15 != 0)
            {
                return;
            }

            foreach (UnitState unit in match.Units.Concat(match.UnitsInside))
            {
                cured += unit.Hurt == null && wereHurt.Remove(unit.Id) ? 1 : 0;
                if (unit.Hurt != null)
                {
                    wereHurt.Add(unit.Id);
                }
            }

            patients = System.Math.Max(patients, match.UnitsInside.Count(unit => unit.IsPatient));
            meals = System.Math.Max(meals, match.Units.Count(unit => unit.NeedTrip != null));
            away = System.Math.Max(away, match.Units.Count(unit => unit.Air is { IsAway: true }));
            sheltered = System.Math.Max(sheltered, MatchFormats.Sides(MatchFormat.FreeForAllFour).Min(match.CountSheltered));
            bought = System.Math.Max(bought, match.Dealings!.Deals.Sum(deal => deal.Brought));
        });

        long eaten = Flow(GoodsFlow.Eaten);
        long enjoyed = Flow(GoodsFlow.Enjoyed);
        int upgraded = match.Buildings.Count(building => match.HomeUpgradeOf(building) != null);
        string found = $"{patients} patients at once, {cured} got well, {meals} out for a meal at once, {eaten} eaten, {enjoyed} enjoyed, {upgraded} homes upgraded, {sheltered} sheltered in each Capital, {bought} Goods brought by deals, {away} off for air, "
            + $"moods {string.Join(", ", MatchFormats.Sides(MatchFormat.FreeForAllFour).Select(side => match.MoodOf(side)!.Step))}, {match.Units.Concat(match.UnitsInside).Count()} people, deals {string.Join("; ", match.Dealings!.Deals.Take(2))}, Carts {string.Join(", ", match.Fleet!.Carts.CountBy(cart => cart.Activity))}, causes {string.Join(", ", match.MoodCausesOf(SideId.Cyan))}";
        output.WriteLine(found);
        Assert.True(patients > 0 && cured > 0 && eaten > 0 && enjoyed > 0 && upgraded > 0 && sheltered > 0 && bought > 0, found);
        Assert.Null(match.FindGoodsError());

        long Flow(GoodsFlow flow) => Enumerable.Range(0, match.Definitions.Goods.Count).Sum(good => match.Stores!.Ledger[flow, good]);
    }
}
