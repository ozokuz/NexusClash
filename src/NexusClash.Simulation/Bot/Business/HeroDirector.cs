using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Has the Hero of a Bot in business use its support ability whenever it is ready: around itself, on a site, on a building that is closed, or on a factory.
/// Its passive works by itself, as it stays near the HQ. It leaves alone what takes a building apart and what needs a point or a Deposit.
/// </summary>
internal sealed class HeroDirector
{
    private double _nextLookAt;

    public void Tick(BusinessWorld world)
    {
        const double LookSeconds = 3d;
        if (world.Seconds < _nextLookAt)
        {
            return;
        }

        _nextLookAt = world.Seconds + LookSeconds;
        if (world.Match.HeroOf(world.Seat) is not { IsAlive: true } own || !world.Match.TryGetUnit(own.Unit, out UnitState hero) || hero is not { IsAlive: true, Hero: HeroState state }
            || state.CooldownOf(AbilitySlot.Support) > 0f || world.Match.Definitions.GetUnit(hero.HeroDefinition).Hero?.AbilityIn(AbilitySlot.Support) is not AbilityRecord ability
            || ability.Effect is TakeApart or SwitchedOff)
        {
            return;
        }

        if (ability.Targeting == AbilityTargeting.Self)
        {
            world.Submit(MatchOrder.CastAbility(world.Seat, hero.Id, AbilitySlot.Support));
        }
        else if (ability.Targeting == AbilityTargeting.Building)
        {
            CastOnBuilding(world, hero, ability);
        }
    }

    private static void CastOnBuilding(BusinessWorld world, UnitState hero, AbilityRecord ability)
    {
        foreach (BuildingState building in world.Home.Buildings)
        {
            bool isSite = building.IsUnderConstruction;
            bool fits = ability.TargetLimits.HasFlag(AbilityTargetLimits.OnlySites) || ability.Effect is CallBuilders ? isSite
                : ability.Effect is OpenSooner ? building.Works.IsClosed || building.AutomaticFactory is { IsSwitching: true }
                : !isSite && building.AutomaticFactory is { IsPaused: false };
            if (!fits)
            {
                continue;
            }

            OrderRejection rejection = world.Submit(MatchOrder.CastAbility(world.Seat, hero.Id, AbilitySlot.Support, building.Position, building.Id)).Rejection;
            if (rejection == OrderRejection.OutOfCastRange)
            {
                world.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, world.Seat, [hero.Id], building.Position, -1f, ability.CastRange * 0.5f));
            }

            if (rejection is OrderRejection.None or OrderRejection.OutOfCastRange)
            {
                return;
            }
        }
    }
}
