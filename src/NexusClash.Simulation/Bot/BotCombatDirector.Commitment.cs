using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Waves where Goods lie in stores. A Side there may never get as many fighters as a usual wave takes, and a few can't bring an HQ down faster than its Workers mend it. So once no
/// fighter has come for a while all of them go together. They don't throw the match away: a wave that meets more than it is turns back, and the next goes only when it is stronger.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>A defence building counts as so many fighters.</summary>
    private const int FightersPerTower = 2;

    private int _lastFighters;
    private long _noFighterSince;

    /// <summary>The strongest force that made a wave turn back, in half places, and how long the Side reckons with it.</summary>
    private int _metStrength;
    private long _reckonsUntil;

    /// <summary>True when no fighter came for as long as a small wave waits for more, and those there are beat what made the last wave turn back.</summary>
    public bool SendsEverybody { get; private set; }

    private void TickCommitment(BotWorld w)
    {
        if (w.Match.Stores == null)
        {
            return;
        }

        // Those that charge or are busy elsewhere count too: they can come.
        List<EntityId> fighters = [];
        foreach (UnitState unit in w.Match.Units)
        {
            if (unit.Side == w.Side && unit is { IsAlive: true, IsFlat: false, Muster: null, Hero: null, Weapon: not null } && BotRoster.IsFighter(w.Match.Definitions.GetUnit(unit.Definition)) && !StaysHome(w, unit))
            {
                fighters.Add(unit.Id);
            }
        }

        _noFighterSince = fighters.Count > _lastFighters ? w.Match.Tick : _noFighterSince;
        _lastFighters = fighters.Count;
        _metStrength = w.Match.Tick < _reckonsUntil ? _metStrength : 0;
        SendsEverybody = fighters.Count >= w.Tuning.FallbackLaunchCount && SecondsSince(w, _noFighterSince) >= w.Tuning.FallbackWaitSeconds && StrengthOf(w, fighters) > _metStrength;
    }

    /// <summary>Calls a wave home when the enemies in sight of it are no weaker; true when it did.</summary>
    private bool TurnsBack(BotWorld w, System.Numerics.Vector3 home)
    {
        if (w.Match.Stores == null || _attackGroup.Count == 0 || IsLastPush)
        {
            return false;
        }

        int met = 0;
        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        foreach (UnitState enemy in _visibleEnemyUnitsBuffer)
        {
            met += enemy.PicksTargets && IsNearAnyAttacker(w, enemy.Position, w.Tuning.LocalThreatRadius) ? w.Match.Definitions.GetUnit(enemy.Definition).HalfPlaces : 0;
        }

        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);
        foreach (BuildingState building in _visibleEnemyBuildingsBuffer)
        {
            met += w.IsDefensive(building) && IsNearAnyAttacker(w, building.Position, w.Tuning.LocalThreatRadius) ? FightersPerTower * UnitRecord.WholePlace : 0;
        }

        if (met < StrengthOf(w, _attackGroup) || HqToFinish(w, w.FindNearestEnemyHq()) != null)
        {
            return false;
        }

        _metStrength = met;
        _reckonsUntil = w.Match.Tick + (long)(w.Tuning.MetStrengthSeconds * TickRate.TicksPerSecond);
        w.Move(_attackGroup, home, 1.5f);
        _attackGroup.Clear();
        IsAwaitingRegroup = true;
        return true;
    }

    /// <summary>True when those who are ready are no stronger than what made the last wave turn back.</summary>
    private bool WouldTurnBack(BotWorld w) => w.Match.Stores != null && !IsLastPush && _metStrength > 0 && StrengthOf(w, _readyAttackersBuffer) <= _metStrength;

    /// <summary>True when a Storm would catch a wave before it is there and back.</summary>
    private bool WouldMeetStorm(BotWorld w)
    {
        if (w.Match.Stores == null || w.Match.SecondsToStorm is not float seconds || w.FindNearestEnemyHq() is not BuildingState enemyHq)
        {
            return false;
        }

        float slowest = 0f;
        foreach (EntityId id in _readyAttackersBuffer)
        {
            UnitState unit = w.Unit(id)!;
            slowest = SimMath.Max(slowest, BotWorld.HorizontalDistance(unit.Position, enemyHq.Position) / SimMath.Max(0.1f, w.Match.PaceOf(unit)));
        }

        return seconds < 2f * slowest;
    }

    private static int StrengthOf(BotWorld w, List<EntityId> fighters)
    {
        int halves = 0;
        foreach (EntityId id in fighters)
        {
            halves += w.Unit(id) is { IsAlive: true } unit ? w.Match.Definitions.GetUnit(unit.Definition).HalfPlaces : 0;
        }

        return halves;
    }

    private static float SecondsSince(BotWorld w, long tick) => (w.Match.Tick - tick) / (float)TickRate.TicksPerSecond;
}
