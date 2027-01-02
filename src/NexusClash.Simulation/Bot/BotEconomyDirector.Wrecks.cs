using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Which Workers take wrecks apart, and which wrecks.</summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Sends Workers to wrecks whose Goods it can use, near enough to pay and away from enemies, and calls them back when some come.</summary>
    public void TickWrecks(BotWorld w)
    {
        if (w.Match.Environment.ComingDeposits == null || w.Hq is not { IsUnderConstruction: false } hq)
        {
            return;
        }

        List<UnitState> enemies = [];
        w.GetVisibleEnemyUnits(enemies);
        IReadOnlyCollection<DefinitionId> used = w.Match.Definitions.GoodsUsedBy(w.Roster.Faction);
        float radius = w.Tuning.LocalThreatRadius;
        List<UnitState> workers = [.. w.Units.Where(unit => unit is { IsAlive: true, Gathering: not null, Builder: not null, Hero: null })];
        WreckTaker.Tick(w.Match, hq, workers,
            worker => worker is { CanWork: true, Hurt: null } && worker.Builder!.ConstructionSite.IsNone && !worker.Gathering!.HasCargo && !w.IsAbroad(worker.Id) && !IsGoingInside(w, worker) && !_placement.IsActiveStationScout(w, worker.Id),
            good => used.Contains(good) && !WouldLieAbout(w, good) ? 1d : 0d, w.Tuning.WreckGoodsPerMinute, wreck => w.ApproachFromHq(hq, wreck.Position, wreck.Footprint), w.Tuning.WreckMaxDistance, IsDangerous,
            order => w.Submit(order).Applied);

        bool IsDangerous(Vector3 place) => enemies.Exists(enemy => enemy.PicksTargets && BotWorld.HorizontalSqrDistance(enemy.Position, place) <= radius * radius);
    }

    /// <summary>True when more of <paramref name="good"/> would only lie about: there is plenty for fighters, and enough to pay for the Hero's building or to bring the Hero back, which may be all that takes any.</summary>
    private static bool WouldLieAbout(BotWorld w, DefinitionId good) =>
        HasPlenty(w.Roster, good, w.Stockpile) && (w.Roster.HeroHome is not BuildingRecord home || w.Stockpile[good] >= SimMath.Max(home.Cost[good], home.HeroHome?.ReviveCost[good] ?? 0));
}
