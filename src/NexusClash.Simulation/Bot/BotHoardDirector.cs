using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// The Hoard, for a Bot whose Faction has that rule (<see cref="HoardRecord"/>): each decision it says how much of it
/// the Bot leaves unspent. With enough fighters for a wave that is the level it wants to attack with, and the wave
/// waits for it a while. It is nothing while the Bot lacks fighters or a building of its opening, sees more enemy
/// fighters than it has, or has an enemy at its HQ: then more of them are worth more than stronger ones.
/// </summary>
internal sealed class BotHoardDirector
{
    private readonly List<UnitState> _enemyUnits = [];
    private float _waitedSeconds;

    /// <summary>The Hoard the Bot doesn't spend.</summary>
    public int Kept { get; private set; }

    /// <summary>
    /// True while the Hoard is above its highest level: more Goods add nothing to it, so fewer Workers gather and more
    /// fight. Not before its Hero building stands: those fighters would use up the Metal it takes.
    /// </summary>
    public bool WantsFighters { get; private set; }

    public void Reset()
    {
        Kept = 0;
        WantsFighters = false;
        _waitedSeconds = 0f;
    }

    public void Tick(BotWorld w, BotCombatDirector combat)
    {
        Kept = 0;
        WantsFighters = w.Roster.Faction.Hoard is HoardRecord { } full && (w.Roster.HeroHome == null || w.HasHeroBuilding()) && w.Match.HoardOf(w.Side) > full.MaxLevel * full.WeightPerLevel;
        if (w.Roster.Faction.Hoard is HoardRecord rule && combat.HqThreat.IsNone && !combat.IsHqRecallActive
            && BotEconomyDirector.HasOpening(w))
        {
            int own = CountHalfPlaces(w, w.Units, own: true);
            w.GetVisibleEnemyUnits(_enemyUnits);
            int needed = (w.Tuning.ReserveCount + w.Tuning.AttackLaunchCount) * UnitRecord.WholePlace;
            if (own >= needed && own >= CountHalfPlaces(w, _enemyUnits, own: false))
            {
                Kept = SimMath.Min(w.Tuning.HoardAttackLevel, rule.MaxLevel) * rule.WeightPerLevel;
            }
        }

        w.KeptHoard = Kept;
    }

    /// <summary>True when a wave that is ready should wait for the Hoard to grow; each call counts <paramref name="deltaTime"/> as waited.</summary>
    public bool HoldsWave(BotWorld w, float deltaTime)
    {
        if (w.Match.HoardOf(w.Side) >= Kept || _waitedSeconds >= w.Tuning.HoardMaxWaitSeconds)
        {
            _waitedSeconds = 0f;
            return false;
        }

        _waitedSeconds += deltaTime;
        return true;
    }

    private static int CountHalfPlaces(BotWorld w, IReadOnlyList<UnitState> units, bool own)
    {
        int halfPlaces = 0;
        foreach (UnitState unit in units)
        {
            if (unit.IsAlive && (own ? w.IsFighter(unit) : unit.PicksTargets))
            {
                halfPlaces += w.Match.Definitions.GetUnit(unit.Definition).HalfPlaces;
            }
        }

        return halfPlaces;
    }
}
