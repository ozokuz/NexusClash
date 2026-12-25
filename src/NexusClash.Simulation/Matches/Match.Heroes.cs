using System;
using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Each Side's one Hero (ADR 0019, ADR 0020): its finished Hero building brings it for free once the
/// Side's respawn timer has run out, or at once for the revive cost, which falls with the timer. A
/// hurt Hero goes into its building as a Unit goes to crew one (see Match.Crews.cs), heals fast
/// there and comes out whole. What the abilities do is in the Match.HeroAbilities files.
/// </summary>
public sealed partial class Match
{
    private readonly SideHero[] _heroes = NewSideHeroes();

    /// <summary><paramref name="side"/>'s Hero, or the time until it gets one.</summary>
    public SideHero HeroOf(SideId side) => _heroes[(int)side];

    /// <summary>What reviving <paramref name="side"/>'s Hero at a <paramref name="building"/> costs now: its full cost times the share of the respawn time left, each Good rounded up.</summary>
    public GoodAmounts ReviveCostOf(SideId side, DefinitionId building)
    {
        if (Definitions.GetBuilding(building).HeroHome is not HeroHomeRecord home)
        {
            return default;
        }

        float full = Definitions.Rules.HeroRespawnSeconds;
        float share = full > 0f ? SimMath.Clamp(HeroOf(side).RespawnSeconds / full, 0f, 1f) : 0f;
        List<GoodAmount> cost = new(home.ReviveCost.Count);
        foreach (GoodAmount amount in home.ReviveCost)
        {
            cost.Add(new GoodAmount(amount.Good, (int)SimMath.Ceiling((amount.Amount * share) - 1e-3f)));
        }

        return [.. cost];
    }

    /// <summary>The live Hero of <paramref name="side"/> standing on the ground, whose abilities work; null while it has none or it is inside a building, and for what is neutral.</summary>
    private UnitState? HeroInPlay(SideId side) =>
        side != SideId.Neutral && _unitsById.TryGetValue(_heroes[(int)side].Unit, out UnitState? unit) && unit.IsAlive ? unit : null;

    private OrderOutcome SubmitReviveHero(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && building != null)
        {
            rejection = ReviveHero(building);
        }

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    private OrderRejection ReviveHero(BuildingState building)
    {
        if (Definitions.GetBuilding(building.Definition).HeroHome is not HeroHomeRecord home)
        {
            return OrderRejection.NotAHeroBuilding;
        }

        if (HeroOf(building.Side).IsAlive)
        {
            return OrderRejection.HeroNotDead;
        }

        if (!building.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (!Goods.TryCharge(building.Side, new GoodsContext(building.Id, building.Position), ReviveCostOf(building.Side, building.Definition)))
        {
            return OrderRejection.NotAffordable;
        }

        SpawnBeside(building, home.Hero);
        return OrderRejection.None;
    }

    /// <summary>One tick of a finished Hero building: it brings the Side's Hero when that is due, and heals the one inside, or gives it its body back first.</summary>
    private void TickHeroHome(BuildingState building)
    {
        if (!building.IsOperational || Definitions.GetBuilding(building.Definition).HeroHome is not HeroHomeRecord home)
        {
            return;
        }

        SideHero hero = HeroOf(building.Side);
        if (!hero.IsAlive)
        {
            if (hero.RespawnSeconds <= 0f)
            {
                SpawnBeside(building, home.Hero);
            }

            return;
        }

        foreach (UnitState unit in UnitsInsideOf(building.Id))
        {
            unit.Hero?.Tick(TickRate.TickSeconds);
            RebuildFromStockpile(unit, building);
            unit.ApplyFractionalHealing(Definitions.Rules.HeroHomeHealPerSecond * TickRate.TickSeconds * WorkSpeedOf(building));
            if (!unit.IsDamaged)
            {
                LeaveBuilding(unit, building);
            }
        }
    }

    private bool IsHeroHomeOf(BuildingState building, UnitState unit) =>
        Definitions.IsHomeOf(Definitions.GetBuilding(building.Definition).HeroHome, unit.Definition);

    /// <summary>True for a Unit with no use for its Hero building: a Hero that is whole and has its body.</summary>
    private static bool IsUnhurtHero(UnitState unit) => unit is { IsDamaged: false, Hero.LostBody: null };

    /// <summary>
    /// Why <paramref name="side"/> may not start Hero building <paramref name="record"/> now: it has one
    /// already, sites included, or another Hero than that building's is alive.
    /// </summary>
    private PlacementRejection CheckHeroBuilding(SideId side, BuildingRecord record)
    {
        if (record.HeroHome is not HeroHomeRecord home)
        {
            return PlacementRejection.None;
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && Definitions.GetBuilding(building.Definition).HeroHome != null)
            {
                return PlacementRejection.BuildingLimitReached;
            }
        }

        if (IsAnotherHeroAlive(side, home.Hero))
        {
            return PlacementRejection.OtherHeroAlive;
        }

        return Mode.Economy?.Heroes?.IsTooEarly(_tick) == true ? PlacementRejection.TooEarlyForHero : PlacementRejection.None;
    }

    private bool IsAnotherHeroAlive(SideId side, DefinitionId hero)
    {
        SideHero current = HeroOf(side);
        return current.IsAlive && LivingUnitOf(current) is UnitState unit && unit.HeroDefinition != hero;
    }

    /// <summary>The Hero's Unit, on the ground or inside a building.</summary>
    internal UnitState? LivingUnitOf(SideHero hero)
    {
        if (_unitsById.TryGetValue(hero.Unit, out UnitState? unit))
        {
            return unit;
        }

        foreach (UnitState inside in _unitsInside)
        {
            if (inside.Id == hero.Unit)
            {
                return inside;
            }
        }

        return null;
    }

    /// <summary>At the removal point: a dead Hero starts its Side's respawn timer.</summary>
    private void NoteHeroLost(UnitState unit)
    {
        if (unit.Hero != null)
        {
            HeroOf(unit.Side).Lose(Definitions.Rules.HeroRespawnSeconds);
        }
    }

    private static SideHero[] NewSideHeroes()
    {
        var heroes = new SideHero[SideIds.All.Count];
        for (int i = 0; i < heroes.Length; i++)
        {
            heroes[i] = new SideHero();
        }

        return heroes;
    }

    private void WalkHeroes(IStateWalker walker)
    {
        foreach (SideHero hero in _heroes)
        {
            hero.Walk(walker);
        }
    }
}
