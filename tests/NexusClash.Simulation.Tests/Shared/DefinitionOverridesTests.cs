using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The balance tool tries numbers by name (tools/balance.py): each changes what it names and nothing else.</summary>
public sealed class DefinitionOverridesTests
{
    [Fact]
    public void ValuesAreChangedByTheirNames()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();

        MatchDefinitions changed = DefinitionOverrides.With(shipped,
        [
            "units.boomer.Weapon.Damage=25",
            "units.boss_grizzik.Hero.Abilities.shoulder_rockets.CooldownSeconds=33.5",
            "buildings.hovel.Cost.scrap=12",
            "buildings.fight_pit.Retrains.boomer.Cost.crystal=9",
            "recipes.scrap_workshop.Outputs.scrap=7",
            "factions.snaggletooths.BotPlan.Expansions.1.MaxCount=5",
            "factions.snaggletooths.BotPlan.Opening=goblin_wood_station,hovel",
            "bot.PileWorkers=1",
        ]);

        Assert.Equal(25, changed.GetUnit(ShippedSnaggletooths.Boomer).Weapon!.Damage);
        Assert.Equal(33.5f, changed.GetUnit(ShippedHeroes.Grizzik).Hero!.Abilities[1].CooldownSeconds);
        Assert.Equal(ShippedGoods.Of(wood: shipped.GetBuilding(ShippedSnaggletooths.Hovel).Cost.Wood, scrap: 12), changed.GetBuilding(ShippedSnaggletooths.Hovel).Cost);
        Assert.Equal(9, changed.GetBuilding(ShippedSnaggletooths.FightPit).RetrainOf(ShippedSnaggletooths.Worker, ShippedSnaggletooths.Boomer)!.Cost[ShippedGoods.Crystal]);
        Assert.True(changed.TryGetRecipe(ShippedSnaggletooths.ScrapWorkshop, out FactoryRecipeRecord? recipe));
        Assert.Equal(7, recipe.Outputs[ShippedGoods.Scrap]);
        BotPlanRecord plan = changed.GetFaction(ShippedSnaggletooths.Id).BotPlan;
        Assert.Equal(5, plan.Expansions[1].MaxCount);
        Assert.Equal([ShippedSnaggletooths.WoodStation, ShippedSnaggletooths.Hovel], plan.Opening);
        Assert.Equal(1, changed.BotTuning.PileWorkers);
        Assert.Equal(shipped.GetUnit(ShippedSnaggletooths.Stabber), changed.GetUnit(ShippedSnaggletooths.Stabber));
        Assert.Equal(shipped.GetFaction(ShippedElarans.Id), changed.GetFaction(ShippedElarans.Id));
    }

    [Theory]
    [InlineData("units.nobody.MaxHp=1")]
    [InlineData("units.boomer.Shoes=1")]
    [InlineData("units.boomer.MaxHp=many")]
    [InlineData("units.boomer.MaxHp")]
    [InlineData("shoes.boomer.MaxHp=1")]
    public void AMistakeIsNamed(string line)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => DefinitionOverrides.With(ShippedDefinitions.Create(), [line]));

        Assert.Contains(line, error.Message);
    }
}
