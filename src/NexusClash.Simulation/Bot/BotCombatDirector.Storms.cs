using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// A wave and the Storm: it leaves only with time to go there, fight and come back, and is home before the Storm breaks. Only one that is about to bring an HQ down stays, whatever the bell says.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>How much earlier than it has to a wave goes home: on the way it stops and makes room.</summary>
    private const float SpareWaySeconds = 15f;

    /// <summary>How long fighters stand in a Storm to bring an HQ down: it takes far longer to kill them.</summary>
    private const float StandInStormSeconds = 20f;

    /// <summary>True when a Storm would catch a wave before it is there, has fought and is back.</summary>
    private bool WouldMeetStorm(BotWorld w)
    {
        if (w.Match.Stores == null || w.Match.SecondsToStorm is not float seconds || w.FindNearestEnemyHq() is not BuildingState enemyHq)
        {
            return false;
        }

        float way = SecondsTo(w, _readyAttackersBuffer, enemyHq.Position);
        return seconds < (2f * way) + (w.Match.CanStormHarm(w.Side) ? AssaultSeconds + SpareWaySeconds : 0f);
    }

    /// <summary>Calls a wave home that would else be caught by the Storm on its way; true when it did.</summary>
    private bool GoesHomeBeforeStorm(BotWorld w, Vector3 home)
    {
        if (w.Match.Stores == null || IsLastPush || w.Match.SecondsToStorm is not float seconds || !w.Match.CanStormHarm(w.Side)
            || seconds > SecondsTo(w, _attackGroup, home) + SpareWaySeconds)
        {
            return false;
        }

        if (BringsHqDownIn(w, seconds + StandInStormSeconds))
        {
            w.StayOut = _attackGroup;
            return false;
        }

        // Once it blows, the way home is no better than the fight.
        if (seconds <= 0f)
        {
            return false;
        }

        SendWaveHome(w, home);
        return true;
    }

    /// <summary>True when those of the wave beside the enemy HQ bring it down in <paramref name="seconds"/>, and nobody is near who could stop them.</summary>
    private bool BringsHqDownIn(BotWorld w, float seconds)
    {
        if (w.FindNearestEnemyHq() is not BuildingState enemyHq || !w.Match.Fog.CanTarget(w.Side, enemyHq.Id))
        {
            return false;
        }

        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        return !_visibleEnemyUnitsBuffer.Exists(enemy => enemy.PicksTargets && IsNearAnyAttacker(w, enemy.Position, w.Tuning.LocalThreatRadius))
            && FirepowerBeside(w, enemyHq, seconds) >= enemyHq.Hp;
    }

    /// <summary>How long the slowest of <paramref name="fighters"/> takes to <paramref name="place"/>.</summary>
    private static float SecondsTo(BotWorld w, List<EntityId> fighters, Vector3 place)
    {
        float slowest = 0f;
        foreach (EntityId id in fighters)
        {
            slowest = w.Unit(id) is UnitState unit ? SimMath.Max(slowest, BotWorld.HorizontalDistance(unit.Position, place) / SimMath.Max(0.1f, w.Match.PaceOf(unit))) : slowest;
        }

        return slowest;
    }

    private void SendWaveHome(BotWorld w, Vector3 home)
    {
        w.Move(_attackGroup, home, 1.5f);
        _attackGroup.Clear();
        IsAwaitingRegroup = true;
    }
}
