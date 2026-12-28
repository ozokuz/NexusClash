using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Which Workers cut a way through a fill, and to what.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Has <paramref name="cutter"/> open the way to the enemy, to its own buildings or to Deposits it needs, where a fill closes it.</summary>
    public void TickClosedWays(BotWorld w, WayCutter cutter)
    {
        if (w.Fill is not BotFillGround ground || w.Hq is not { IsUnderConstruction: false } hq)
        {
            return;
        }

        List<UnitState> workers = [.. w.Units.Where(unit => unit is { IsAlive: true, Gathering: not null, Builder: not null, Hero: null })];
        cutter.Tick(w.Match, hq, ground, workers, worker => worker is { CanWork: true, Hurt: null } && worker.Builder!.ConstructionSite.IsNone && !w.IsAbroad(worker.Id) && !IsGoingInside(w, worker) && !_placement.IsActiveStationScout(w, worker.Id),
            good => IsNeeded(w, good), w.Tuning.DepositSiteMaxDistance, w.KnownEnemyHqs(), order => w.Submit(order).Applied);
    }

    /// <summary>True for a Good whose Deposits its Stations gather at or its buildings stand on.</summary>
    private static bool IsNeeded(BotWorld w, DefinitionId good) =>
        (w.Roster.StationIndexOf(good) >= 0 && !w.Roster.GathersAroundDeposits(good))
        || w.Match.Definitions.Recipes.Any(recipe => recipe.OnDeposit == good && w.Roster.Faction.Buildings.Contains(recipe.Factory));
}
