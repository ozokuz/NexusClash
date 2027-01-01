using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>What a Bot has from Glades: Relics, and buildings on emptied ones.</summary>
internal sealed partial class FieldDesk
{
    /// <summary>Its Relic with the power <typeparamref name="T"/> that works for it and can be used now; null without one.</summary>
    public (EntityId Relic, T Power)? ReadyRelic<T>()
        where T : RelicPower
    {
        foreach (GladeBurdenView burden in Glades?.Burdens ?? [])
        {
            if (burden is { IsAtWork: true, RestSeconds: <= 0f } && Building(burden.At)?.Side == Side && Burden(burden.Kind).Relic?.PowerOf<T>() is T power)
            {
                return (burden.Id, power);
            }
        }

        return null;
    }

    /// <summary>True for one of its own that carries <paramref name="burden"/> or comes for it.</summary>
    public bool IsCarrying(EntityId unit, EntityId burden) => world.Unit(unit) is { IsAlive: true } && world.Match.BurdenOf(unit)?.Id == burden;

    /// <summary>Its own Workers in the open space inside <paramref name="screen"/>, those in a building there left out.</summary>
    public List<EntityId> HandsIn(CoverScreen screen)
    {
        List<EntityId> hands = [];
        foreach (UnitState unit in world.Units)
        {
            if (unit is { IsAlive: true, Hurt: null, CanWork: true, Hero: null } && unit.Gathering != null && screen.IsInsideAt(unit.Position))
            {
                hands.Add(unit.Id);
            }
        }

        return hands;
    }

    /// <summary>What <paramref name="recipe"/> makes in a minute less what it takes, in Credits.</summary>
    public double WorthAMinute(FactoryRecipeRecord recipe) => recipe.CycleSeconds <= 0f ? 0d : (Chances.EffectWorth.Of(recipe.Outputs, this) - Chances.EffectWorth.Of(recipe.Inputs, this)) * 60d / recipe.CycleSeconds;

    /// <summary>What somebody who fills all empty places of <paramref name="building"/>, one of its own, would make there in a minute; 0 where nobody is missing.</summary>
    public double WorthOfCrewIn(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (!building.IsOperational || record is not { Crew: not null, Places: > 0 } || world.Match.IsCamp(building.Definition) || building.AutomaticFactory?.Recipe is not DefinitionId making)
        {
            return 0d;
        }

        foreach (FactoryRecipeRecord recipe in Definitions.RecipesOf(record.Id))
        {
            if (recipe.Id == making)
            {
                return SimMath.Max(0d, WorthAMinute(recipe)) * world.Match.EmptyPlacesOf(building) / record.Places;
            }
        }

        return 0d;
    }

    /// <summary>What it could build on an emptied Glade as dangerous as <paramref name="danger"/>: only what works by itself from nothing, as nobody comes by to feed it or to stand guard there.</summary>
    public IEnumerable<(BuildingRecord Building, FactoryRecipeRecord Recipe)> RuinsFor(GladeDanger danger)
    {
        foreach (BuildingRecord building in Definitions.Buildings)
        {
            if (building.Ruin is not Rebuilt rebuilt || rebuilt.Danger != danger || !world.MayPlace(building.Id))
            {
                continue;
            }

            foreach (FactoryRecipeRecord recipe in Definitions.RecipesOf(building.Id))
            {
                if (recipe.Inputs.IsEmpty && !recipe.Outputs.IsEmpty)
                {
                    yield return (building, recipe);
                    break;
                }
            }
        }
    }

    public GoodAmounts CostOf(DefinitionId building) => world.BuildingCost(building);

    /// <summary>True for a building on an emptied Glade.</summary>
    public bool IsRuin(BuildingState building) => Definitions.GetBuilding(building.Definition).Ruin is Rebuilt;

    /// <summary>How much of a Good one Worker carries.</summary>
    public int HandLoad => Mode.Stores?.HandLoad ?? 1;

    /// <summary>The Good of which most lies ready in <paramref name="building"/> for somebody to fetch, where no hauler does that; null when nothing does.</summary>
    public GoodAmount? LeftIn(BuildingState building)
    {
        if (world.Match.Stores is not LocalStores stores || stores.CircleOf(building.Id) != null || stores.At(building.Id)?.OutTray is not GoodsStore tray)
        {
            return null;
        }

        GoodAmount most = default;
        for (int good = 0; good < stores.Goods.Count; good++)
        {
            most = tray.Fetchable(good) > most.Amount ? new GoodAmount(stores.Goods[good], tray.Fetchable(good)) : most;
        }

        return most.Amount > 0 ? most : null;
    }

    /// <summary>True while one of its own fetches from <paramref name="building"/>.</summary>
    public bool IsEmptied(EntityId building)
    {
        foreach (UnitState unit in world.Units)
        {
            if (unit.IsAlive && world.Match.Stores?.AskOf(unit.Id)?.From == building)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The groups of animals on the Map, of which it may ask only about those it sees or has seen.</summary>
    public IReadOnlyList<AnimalGroup> Animals => world.Match.AnimalGroups;

    /// <summary>What they are and do.</summary>
    public WildlifeRecord RecordOf(AnimalGroup group) => world.Match.Environment.Wildlife[group.Kind];

    /// <summary>True when they keep others from a Deposit.</summary>
    public bool IsGuard(AnimalGroup group) => world.Match.GuardRadiusOf(group) != null;

    /// <summary>The nearest of them to <paramref name="from"/> that it sees; none when it sees none.</summary>
    public EntityId NearestSeen(AnimalGroup group, Vector3 from)
    {
        EntityId nearest = EntityId.None;
        float best = float.MaxValue;
        foreach (EntityId member in group.Members)
        {
            if (PlaceOf(member) is Vector3 place && BotWorld.HorizontalSqrDistance(place, from) is float sqr && sqr < best)
            {
                (nearest, best) = (member, sqr);
            }
        }

        return nearest;
    }

    /// <summary>What the Deposit they live at is worth to it; 0 for one that none of its Stations gathers.</summary>
    public double WorthOfFood(AnimalGroup group) =>
        world.Match.TryGetDeposit(group.Food, out DepositState food) && food.PlaceGood is DefinitionId good && GathersFromStation(good) ? WorthOf(new GoodAmount(good, food.RemainingYield)) : 0d;

    private bool GathersFromStation(DefinitionId good)
    {
        foreach (DefinitionId building in world.Match.FactionOf(Side).Buildings)
        {
            if (Definitions.GetBuilding(building).StationGood == good)
            {
                return true;
            }
        }

        return false;
    }
}
