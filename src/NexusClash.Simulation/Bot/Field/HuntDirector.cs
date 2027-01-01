using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Bot.Chances;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// What a Bot does about animals that keep it from a Deposit. It remembers those it has seen and builds elsewhere as long as it can, and with fighters to spare it goes and kills them, one group at a time, when what they leave and
/// what they guard is worth the time. Animals that bother nobody it lets be.
/// </summary>
internal sealed class HuntDirector
{
    private readonly HashSet<AnimalGroup> _known = [];
    private readonly Dictionary<AnimalGroup, double> _rests = [];
    private readonly List<EntityId> _force = [];
    private AnimalGroup? _prey;

    /// <summary>The ones it has seen that are still there.</summary>
    public IReadOnlyCollection<AnimalGroup> Known => _known;

    /// <summary>Looks who is there, and leads the hunt that is on.</summary>
    public void Watch(FieldDesk desk, BotCombatDirector combat)
    {
        foreach (AnimalGroup group in desk.Animals)
        {
            if (!_known.Contains(group) && desk.IsGuard(group) && !desk.NearestSeen(group, group.Home).IsNone)
            {
                _known.Add(group);
            }
        }

        _known.RemoveWhere(group => !desk.IsGuard(group));
        if (_prey is not AnimalGroup prey)
        {
            return;
        }

        _force.RemoveAll(unit => desk.Unit(unit) is not { IsAlive: true });
        if (!_known.Contains(prey) || _force.Exists(unit => !combat.IsInAttackGroup(unit) && combat.IsTaken(desk.Unit(unit)!)) || combat.IsHqRecallActive || desk.IsStormNear || _force.Count < desk.RecordOf(prey).Count)
        {
            End(desk);
            return;
        }

        Vector3 middle = Vector3.Zero;
        _force.ForEach(unit => middle += desk.Unit(unit)!.Position / _force.Count);
        EntityId next = desk.NearestSeen(prey, middle);
        List<EntityId> idle = _force.FindAll(unit => desk.Unit(unit) is UnitState own && (next.IsNone ? !own.Mover.IsMoving : own.Weapon?.Target.IsLive != true));
        if (idle.Count > 0)
        {
            desk.Does(next.IsNone ? MatchOrder.GroupMove(MatchOrderKind.AttackMove, desk.Side, [.. idle], prey.Home, -1f, 2f) : MatchOrder.ForUnits(MatchOrderKind.Attack, desk.Side, [.. idle], next));
        }
    }

    /// <summary>Begins a hunt on the nearest group that is worth one.</summary>
    public void Tick(FieldDesk desk, BotCombatDirector combat)
    {
        if (_prey != null || _known.Count == 0 || desk.IsStormNear || combat.IsHqRecallActive || desk.Seconds < desk.Rules.FirstSeconds)
        {
            return;
        }

        // A wave that is still in town hunts first: one is ready so seldom that else nobody ever would.
        List<UnitState> fighters = desk.Fighters(unit => combat.IsInAttackGroup(unit.Id) ? BotWorld.HorizontalDistance(unit.Position, desk.Home) > desk.Rules.TownMeters : combat.IsTaken(unit));
        AnimalGroup? best = null;
        double nearest = desk.Rules.ReachMeters;
        foreach (AnimalGroup group in desk.Animals)
        {
            WildlifeRecord animal = desk.RecordOf(group);
            double meters = _known.Contains(group) && desk.Seconds >= _rests.GetValueOrDefault(group) ? desk.MetersTo(group.Home) : double.PositiveInfinity;
            int wanted = animal.Count * desk.Rules.FightersPerCreature;
            if (meters < nearest && fighters.Count >= wanted && desk.Pays(desk.WorthOfFood(group) + (EffectWorth.Of(animal.Leaves, desk) * animal.Count), desk.LabourOf(wanted, desk.WayTo(group.Home) * 2d)))
            {
                (best, nearest) = (group, meters);
            }
        }

        if (best == null)
        {
            return;
        }

        _prey = best;
        fighters.Sort((a, b) => BotWorld.HorizontalSqrDistance(a.Position, best.Home).CompareTo(BotWorld.HorizontalSqrDistance(b.Position, best.Home)) is int order && order != 0 ? order : a.Id.CompareTo(b.Id));
        _force.AddRange(fighters.GetRange(0, desk.RecordOf(best).Count * desk.Rules.FightersPerCreature).ConvertAll(unit => unit.Id));
        desk.Keep(_force);
        desk.Does(MatchOrder.GroupMove(MatchOrderKind.AttackMove, desk.Side, [.. _force], best.Home, -1f, 2f));
    }

    private void End(FieldDesk desk)
    {
        desk.SendHome(_force);
        _force.ForEach(desk.LetGo);
        _force.Clear();
        _rests[_prey!] = desk.Seconds + desk.Rules.RestSeconds;
        _prey = null;
    }
}
