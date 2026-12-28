using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Sends fighters at home after enemy thieves in sight near the Side's buildings, wherever those stand; thieves close to the HQ are
/// answered like any other threat to it. Without a Unit that steals in sight it does nothing.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>The thief each fighter on a hunt is after.</summary>
    private readonly Dictionary<EntityId, EntityId> _hunts = new();

    private void HuntThieves(BotWorld w, EntityId hqThreat, Vector3 hqRallyPoint)
    {
        List<UnitState> thieves = hqThreat.IsNone ? ThievesInReach(w) : [];
        ForgetDeadHunters(w);
        foreach (UnitState unit in w.Units)
        {
            if (_hunts.TryGetValue(unit.Id, out EntityId prey) && !KeepsHunting(w, unit, prey, thieves))
            {
                _hunts.Remove(unit.Id);
                if (hqThreat.IsNone && unit is { IsAlive: true, Weapon.IsLoaded: true } && w.IsFighter(unit) && !_attackGroup.Contains(unit.Id))
                {
                    w.Move(unit.Id, hqRallyPoint, 1.5f);
                }
            }
        }

        foreach (UnitState thief in thieves)
        {
            int hunters = 0;
            foreach (EntityId prey in _hunts.Values)
            {
                hunters += prey == thief.Id ? 1 : 0;
            }

            while (hunters < w.Tuning.ThiefHunters && NearestFreeFighter(w, thief.Position) is UnitState fighter
                && w.ForUnit(MatchOrderKind.Attack, fighter.Id, thief.Id).Applied)
            {
                _hunts[fighter.Id] = thief.Id;
                hunters++;
            }
        }
    }

    /// <summary>Drops the hunts of fighters that died, which would count towards how many go after a thief.</summary>
    private void ForgetDeadHunters(BotWorld w)
    {
        foreach (EntityId id in new List<EntityId>(_hunts.Keys))
        {
            if (w.Unit(id) is not { IsAlive: true })
            {
                _hunts.Remove(id);
            }
        }
    }

    private bool KeepsHunting(BotWorld w, UnitState hunter, EntityId prey, List<UnitState> thieves)
    {
        if (!w.IsFighter(hunter) || _attackGroup.Contains(hunter.Id) || hunter.Weapon is not { IsLoaded: true } weapon || !thieves.Exists(thief => thief.Id == prey))
        {
            return false;
        }

        return BotWorld.IsAttacking(weapon, prey) || w.ForUnit(MatchOrderKind.Attack, hunter.Id, prey).Applied;
    }

    /// <summary>The enemy Units in sight that steal and are near a building of the Side, in entity-id order.</summary>
    private List<UnitState> ThievesInReach(BotWorld w)
    {
        List<UnitState> thieves = [];
        foreach (UnitState unit in w.Match.Units)
        {
            // Hardly any Unit is a thief, and to find out which are in sight is the dear part.
            if (w.IsThief(unit) && w.IsVisibleEnemy(unit) && IsNearOwnBuilding(w, unit.Position))
            {
                thieves.Add(unit);
            }
        }

        return thieves;
    }

    private static bool IsNearOwnBuilding(BotWorld w, Vector3 position)
    {
        foreach (BuildingState building in w.Buildings)
        {
            if (building.IsAlive && BotWorld.HorizontalDistance(building.Position, position) <= w.Tuning.ThiefHuntRadius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The loaded fighter nearest to <paramref name="position"/> that is with no wave, hunts nobody yet and isn't rearming; one that dies of its strike goes only where <see cref="AimOneStrikers"/> sends it.</summary>
    private UnitState? NearestFreeFighter(BotWorld w, Vector3 position)
    {
        UnitState? nearest = null;
        float best = float.MaxValue;
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || unit.Weapon is not { IsLoaded: true } weapon || !w.IsFighter(unit) || BotWorld.IsRearming(weapon)
                || _attackGroup.Contains(unit.Id) || _hunts.ContainsKey(unit.Id) || StrikesOnce(w, unit) || _hero.IsTravelling(unit.Id))
            {
                continue;
            }

            float sqr = BotWorld.HorizontalSqrDistance(unit.Position, position);
            if (sqr < best)
            {
                (nearest, best) = (unit, sqr);
            }
        }

        return nearest;
    }
}
