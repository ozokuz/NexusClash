using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// How the Bot's Hero leaves its body (<see cref="LeaveBody"/>) and gets it back, and which buildings are worth
/// Cranking all at once (<see cref="KickCranks"/>).
/// </summary>
internal sealed partial class BotHeroDirector
{
    // --- Leaving the body ---------------------------------------------------------------------

    /// <summary>
    /// Leaves the body behind when that saves the Hero, badly hurt with enemies near, or when it stands without
    /// armour among enough enemies to hurt. Either way it lands toward home.
    /// </summary>
    private void TryLeaveBody(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (hero.LostBody != null || !unit.CanAct || unit.Conditions.IsSilenced
            || record.SlotOf<LeaveBody>() is not AbilitySlot slot || hero.CooldownOf(slot) > 0f
            || record.AbilityIn(slot) is not { Effect: LeaveBody leave } ability)
        {
            return;
        }

        bool isWorthIt = _isRetreating
            ? IsEngaged(w, unit)
            : unit.Conditions.Armour == 0 && CountEnemiesNear(unit.Position, leave.BlastRadius) >= w.Tuning.HeroClusterSize;
        if (!isWorthIt)
        {
            return;
        }

        Vector3 home = w.GetHqRallyPoint(w.RequiredHq) - unit.Position;
        float angle = BotWorld.Atan2(home.Z, home.X);
        float reach = SimMath.Min(ability.CastRange - 0.5f, SimMath.Max(1f, BotWorld.HorizontalDistance(home, Vector3.Zero)));
        for (int step = 0; step < 5; step++)
        {
            if (Cast(w, unit, slot, BotWorld.OnRing(unit.Position, BotWorld.GetAlternatingRingAngle(angle, step, 12), reach)))
            {
                return;
            }
        }
    }

    /// <summary>True for a Hero without its body whose Side has all it still needs, and a building to rebuild it in.</summary>
    private static bool CanRebuildAtHome(BotWorld w, HeroState hero, HeroRecord record)
    {
        if (hero.LostBody is not DefinitionId body || record.EffectOf<LeaveBody>() is not LeaveBody leave || w.Stockpile[leave.Good] < hero.GoodsToRebuild)
        {
            return false;
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (building is { IsOperational: true, IsClosedToUnits: false }
                && w.Match.Definitions.IsHomeOf(w.Match.Definitions.GetBuilding(building.Definition).HeroHome, body))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sends a Hero without its body for a new one: into its building when the Side has the Goods, else to the
    /// nearest safe Pile of them near the base, else home. False while home is under attack: then it helps there.
    /// </summary>
    private bool SeekBody(BotWorld w, UnitState unit, HeroState hero, HeroRecord record)
    {
        if (_isRebuilding)
        {
            Retreat(w, unit);
            return true;
        }

        if (record.EffectOf<LeaveBody>() is LeaveBody leave && NearestSafePile(w, unit, leave.Good) is Vector3 pile)
        {
            WalkTo(w, unit, pile, tolerance: 0.5f);
            return true;
        }

        if (BotWorld.HorizontalDistance(unit.Position, w.RequiredHq.Position) <= w.Tuning.HqDefenseRadius && IsEngaged(w, unit))
        {
            return false;
        }

        WalkTo(w, unit, w.GetHqRallyPoint(w.RequiredHq), w.Tuning.RallyArrivalTolerance);
        return true;
    }

    private Vector3? NearestSafePile(BotWorld w, UnitState unit, DefinitionId good)
    {
        Vector3? nearest = null;
        float best = float.PositiveInfinity;
        foreach (GroundPile pile in w.Match.Piles)
        {
            float distance = BotWorld.HorizontalDistance(pile.Position, unit.Position);
            if (pile.Good == good && distance < best && w.Match.Fog.IsVisible(w.Side, pile.Position)
                && w.FromHq(w.RequiredHq, pile.Position) <= w.Tuning.PileMaxDistance
                && CountEnemiesNear(pile.Position, w.Tuning.LocalThreatRadius) == 0)
            {
                (nearest, best) = (pile.Position, distance);
            }
        }

        return nearest;
    }

    // --- Rockets ------------------------------------------------------------------------------

    /// <summary>The nearest enemy defence building within <paramref name="reach"/>, for what hits buildings too.</summary>
    private Vector3? NearestDefence(UnitState unit, float reach)
    {
        Vector3? nearest = null;
        float best = reach;
        foreach (BuildingState building in _enemyBuildings)
        {
            float distance = BotWorld.HorizontalDistance(building.Position, unit.Position);
            if (distance <= best)
            {
                (nearest, best) = (building.Position, distance);
            }
        }

        return nearest;
    }

    // --- Cranks -------------------------------------------------------------------------------

    /// <summary>How many of the Side's buildings within <paramref name="radius"/> of <paramref name="point"/> have a Crank and work to do faster.</summary>
    private int CountToCrank(BotWorld w, Vector3 point, float radius)
    {
        int count = 0;
        foreach (BuildingState building in w.Buildings)
        {
            count += Match.DistanceToEdge(building, point) <= radius && IsBusyWithCrank(w, building) ? 1 : 0;
        }

        return count;
    }

    /// <summary>The own building with the most others to Crank around it; null when there are too few.</summary>
    private BuildingState? BuildingToCrankAround(BotWorld w, UnitState unit, float radius)
    {
        BuildingState? best = null;
        int most = w.Tuning.HeroBuildingsToCrank - 1;
        foreach (BuildingState building in w.Buildings)
        {
            // It stops a little short of the middle.
            if (IsBusyWithCrank(w, building)
                && CountToCrank(w, building.Position, radius - w.Tuning.HeroFollowStoppingDistance) is int count
                && (count > most || (count == most && best != null && Match.DistanceToEdge(building, unit.Position) < Match.DistanceToEdge(best, unit.Position))))
            {
                (best, most) = (building, count);
            }
        }

        return best;
    }

    private bool IsBusyWithCrank(BotWorld w, BuildingState building)
    {
        BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
        if (record.Crank == null || !building.IsOperational || building.IsDeconstructing || building.Conditions.IsKicked)
        {
            return false;
        }

        return IsWorking(w, building)
            || (record.Arrivals != null && w.Match.HalfPlacesUsedBy(w.Side) < w.Match.UnitCapOf(w.Side) * UnitRecord.WholePlace)
            || (record.WeaponDamage > 0 && CountEnemiesNear(building.Position, record.WeaponRange) > 0)
            || (record.Retrains.Count > 0 && IsRetraining(w, building));
    }

    private static bool IsRetraining(BotWorld w, BuildingState building)
    {
        foreach (UnitState unit in w.Match.UnitsInside)
        {
            if (unit.Inside == building.Id && unit.Retraining != null)
            {
                return true;
            }
        }

        return false;
    }
}
