using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Fighters good for one thing: those whose strike kills them are sent at the strongest enemies near them, no more at one than it
/// takes, and those stronger on their home ground stay there. Without such Units it does nothing.
/// </summary>
internal sealed partial class BotCombatDirector
{
    /// <summary>What each fighter that dies of its strike is sent at; the others follow the wave or wait at home.</summary>
    private readonly Dictionary<EntityId, EntityId> _strikes = new();

    private static bool IsHomeGuard(BotWorld w, UnitState unit) => w.Match.Definitions.GetUnit(unit.Definition).HomeGround != null;

    /// <summary>True for one that joins no attack: it comes along only once the Side holds nobody back.</summary>
    private bool StaysHome(BotWorld w, UnitState unit) => !IsAllIn && !IsLastPush && IsHomeGuard(w, unit);

    private void AimOneStrikers(BotWorld w)
    {
        UnitState[] strikers = [.. w.Units.Where(unit => unit.IsAlive && w.IsFighter(unit) && w.Match.Definitions.GetUnit(unit.Definition).Weapon is { KillsUser: true })];
        if (strikers.Length == 0)
        {
            _strikes.Clear();
            return;
        }

        List<StrikeTarget> targets = StrikeTargets(w);
        Dictionary<EntityId, EntityId> earlier = new(_strikes);
        _strikes.Clear();

        // Those under way go on first, so that nobody is called back for one that is nearer.
        foreach (UnitState striker in strikers.OrderBy(unit => earlier.ContainsKey(unit.Id) ? 0 : 1))
        {
            int damage = w.Match.Definitions.GetUnit(striker.Definition).Weapon!.Damage;
            StrikeTarget? target = targets.Find(each => earlier.TryGetValue(striker.Id, out EntityId before) && each.Id == before && each.HpLeft > 0)
                ?? targets.Find(each => each.HpLeft > 0 && BotWorld.HorizontalDistance(each.Position, striker.Position) <= w.Tuning.LocalThreatRadius);
            if (target != null
                && (BotWorld.IsAttacking(striker.Weapon!, target.Id) || w.ForUnit(MatchOrderKind.Attack, striker.Id, target.Id).Applied))
            {
                target.HpLeft -= damage;
                _strikes[striker.Id] = target.Id;
            }
        }
    }

    /// <summary>The enemies in sight worth a fighter's life, the strongest first: Heroes, then those that fight and defence buildings by their HP.</summary>
    private List<StrikeTarget> StrikeTargets(BotWorld w)
    {
        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);
        IEnumerable<StrikeTarget> units = _visibleEnemyUnitsBuffer.Where(enemy => enemy.PicksTargets || enemy.Hero != null)
            .Select(enemy => new StrikeTarget(enemy.Id, enemy.Position, enemy.Hero != null, enemy.MaxHp) { HpLeft = enemy.Hp });
        IEnumerable<StrikeTarget> towers = _visibleEnemyBuildingsBuffer.Where(w.IsDefensive)
            .Select(tower => new StrikeTarget(tower.Id, tower.Position, IsHero: false, tower.MaxHp) { HpLeft = tower.Hp });

        // A stable sort: equal ones keep entity-id order.
        return [.. units.Concat(towers).OrderByDescending(target => target.IsHero ? 1 : 0).ThenByDescending(target => target.MaxHp)];
    }

    /// <summary>An enemy to strike, with what the fighters already sent at it leave of its HP.</summary>
    private sealed record StrikeTarget(EntityId Id, Vector3 Position, bool IsHero, int MaxHp)
    {
        public int HpLeft { get; set; }
    }
}
