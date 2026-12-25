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

    /// <summary>True for one that dies of its strike, so that it goes only where <see cref="AimOneStrikers"/> sends it or a wave goes.</summary>
    private static bool StrikesOnce(BotWorld w, UnitState unit) => w.Match.Definitions.GetUnit(unit.Definition).Weapon is { KillsUser: true };

    /// <summary>How many fighters make a wave: what the plan says, or else what is usual.</summary>
    private static int WaveSize(BotWorld w) => w.Roster.Plan.WaveSize > 0 ? w.Roster.Plan.WaveSize : w.Tuning.AttackLaunchCount;

    /// <summary>How many do when no more came for a while: as large a part of the plan's as is usual.</summary>
    private static int FallbackWaveSize(BotWorld w) =>
        w.Roster.Plan.WaveSize > 0 ? w.Roster.Plan.WaveSize * w.Tuning.FallbackLaunchCount / SimMath.Max(1, w.Tuning.AttackLaunchCount) : w.Tuning.FallbackLaunchCount;

    /// <summary>Sends them at the strongest enemies near each, and those at home at <paramref name="hqThreat"/> wherever it is, when nothing better is there.</summary>
    private void AimOneStrikers(BotWorld w, EntityId hqThreat)
    {
        UnitState[] strikers = [.. w.Units.Where(unit => unit.IsAlive && w.IsFighter(unit) && StrikesOnce(w, unit))];
        if (strikers.Length == 0)
        {
            _strikes.Clear();
            return;
        }

        List<StrikeTarget> targets = StrikeTargets(w);
        Dictionary<EntityId, EntityId> earlier = new(_strikes);
        _strikes.Clear();
        if (HqWithinTheirMeans(w, strikers) is BuildingState hq)
        {
            // The attack leaves what it was sent at before.
            targets.Insert(0, new StrikeTarget(hq.Id, hq.Position, IsHero: false, hq.MaxHp) { HpLeft = hq.Hp });
            _attackGroup.ForEach(id => earlier.Remove(id));
        }

        if (!hqThreat.IsNone && !targets.Exists(target => target.Id == hqThreat) && w.Unit(hqThreat) is UnitState intruder)
        {
            targets.Add(new StrikeTarget(intruder.Id, intruder.Position, IsHero: false, intruder.MaxHp) { HpLeft = intruder.Hp });
        }

        // Those under way go on first, so that nobody is called back for one that is nearer.
        foreach (UnitState striker in strikers.OrderBy(unit => earlier.ContainsKey(unit.Id) ? 0 : 1))
        {
            int damage = w.Match.Definitions.GetUnit(striker.Definition).Weapon!.Damage;
            StrikeTarget? target = targets.Find(each => earlier.TryGetValue(striker.Id, out EntityId before) && each.Id == before && each.HpLeft > 0)
                ?? targets.Find(each => each.HpLeft > 0
                    && (BotWorld.HorizontalDistance(each.Position, striker.Position) <= w.Tuning.LocalThreatRadius || (each.Id == hqThreat && !_attackGroup.Contains(striker.Id))));
            if (target != null
                && (BotWorld.IsAttacking(striker.Weapon!, target.Id) || w.ForUnit(MatchOrderKind.Attack, striker.Id, target.Id).Applied))
            {
                target.HpLeft -= damage;
                _strikes[striker.Id] = target.Id;
            }
        }
    }

    /// <summary>
    /// An enemy HQ in sight that those of the attack beside it can bring down together, or any there once the Bot is all in:
    /// that ends the match, while every fighter struck instead is made again. Null when there is none.
    /// </summary>
    private BuildingState? HqWithinTheirMeans(BotWorld w, UnitState[] strikers)
    {
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);
        return _visibleEnemyBuildingsBuffer.Find(building => w.Match.Definitions.GetBuilding(building.Definition).IsHq
            && strikers.Where(unit => _attackGroup.Contains(unit.Id) && BotWorld.HorizontalDistance(unit.Position, building.Position) <= w.Tuning.LocalThreatRadius)
                .Sum(unit => w.Match.Definitions.GetUnit(unit.Definition).Weapon!.Damage) >= (IsAllIn ? 1 : building.Hp));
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
