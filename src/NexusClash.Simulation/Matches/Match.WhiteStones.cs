using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The white stones of Map events, and the ropes round an arena. Inside the stones no Unit attacks or is attacked, and no shot goes in or out. They are no shelter: one that attacked a moment ago stands among them as
/// it would anywhere else until that is some time ago. In an arena those inside fight only each other.
/// </summary>
public sealed partial class Match
{
    /// <summary>How fast one leaves an arena that is thrown out, in metres a second.</summary>
    private const float ThrowSpeed = 9f;

    /// <summary>What Map events hold in open country; null in a match without that.</summary>
    private readonly LongEventState? _long;

    internal LongEventState? LongEvents => _long;

    void IEventHost.PutRing(Vector3 center, float radius, bool isArena) => _long!.Rings.Add(new PeaceRing(_hosted!.Id, center, radius, 0, isArena));

    /// <summary>Marks who stands in a ring now, once in each tick after everybody walked. What it finds holds for the tick that follows.</summary>
    private void TickRings(LongEventState state)
    {
        long forgiven = _tick - TicksOf((int)EventRules!.Open!.TruceSeconds);
        foreach ((int unit, long at) in new List<KeyValuePair<int, long>>(state.LastAttacks))
        {
            if (at < forgiven)
            {
                state.LastAttacks.Remove(unit);
            }
        }

        if (state.Rings.Count == 0)
        {
            return;
        }

        state.Rings.RemoveAll(ring => ring.Until > 0 && _tick >= ring.Until);
        if (!state.Rings.Exists(ring => ring.IsArena))
        {
            state.Barred.Clear();
            state.Beaten.Clear();
        }

        state.Sheltered.Clear();
        state.InArena.Clear();
        foreach (UnitState unit in _units)
        {
            foreach (PeaceRing ring in state.Rings)
            {
                if (!ring.Has(unit.Position))
                {
                    continue;
                }

                if (ring.IsArena)
                {
                    // Everybody else walks over that ground as if it were empty: they reach nobody in the arena, and nobody there reaches them.
                    if (unit.Hero != null && !state.Barred.Contains(unit.Id))
                    {
                        state.InArena.Add(unit.Id);
                    }
                }
                else if (!state.LastAttacks.ContainsKey(unit.Id.Value))
                {
                    state.Sheltered.Add(unit.Id);
                }

                break;
            }
        }

        MarkRings(state);
    }

    IReadOnlyList<EntityId> IEventHost.TakeBeaten()
    {
        EntityId[] beaten = [.. _long!.Beaten];
        _long.Beaten.Clear();
        return beaten;
    }

    void IEventHost.ThrowOut(EntityId hero, Vector3 center, float distance, int silentSeconds)
    {
        _long!.Barred.Add(hero);
        if (!_unitsById.TryGetValue(hero, out UnitState? unit) || !unit.IsAlive)
        {
            return;
        }

        unit.Ring = RingKind.None;
        _long.InArena.Remove(hero);
        float left = distance - UnitMover.FlatDistance(unit.Position, center);
        if (left > 0f)
        {
            ClearOrders(unit);
            PushAway(unit, center, left, ThrowSpeed);
        }

        if (silentSeconds > 0)
        {
            unit.Conditions.Give(new UnitCondition(UnitConditionKind.Silenced, silentSeconds), unit.Side);
        }
    }

    /// <summary>True when <paramref name="amount"/> would end <paramref name="unit"/> in an arena, where nobody dies but with its Side: it keeps its last HP, and its contest hears of it.</summary>
    private bool IsSparedInArena(UnitState unit, int amount)
    {
        if (unit.Ring != RingKind.Arena || amount < unit.Hp || !unit.IsAlive || IsOutOfPlay(unit.Side))
        {
            return false;
        }

        if (!_long!.Beaten.Contains(unit.Id))
        {
            _long.Beaten.Add(unit.Id);
        }

        return true;
    }

    private void MarkRings(LongEventState state)
    {
        foreach (UnitState unit in _units)
        {
            unit.Ring = RingKind.None;
        }

        foreach (EntityId id in state.Sheltered)
        {
            SetRing(id, RingKind.WhiteStones);
        }

        foreach (EntityId id in state.InArena)
        {
            SetRing(id, RingKind.Arena);
        }
    }

    private void SetRing(EntityId id, RingKind ring)
    {
        if (_unitsById.TryGetValue(id, out UnitState? unit))
        {
            unit.Ring = ring;
        }
    }

    /// <summary>The rings of <paramref name="run"/> go, white stones after their own time.</summary>
    private void EndRings(MapEventRun run)
    {
        for (int i = (_long?.Rings.Count ?? 0) - 1; i >= 0; i--)
        {
            PeaceRing ring = _long!.Rings[i];
            if (ring.Event == run.Id)
            {
                _long.Rings[i] = ring with { Until = _tick + (ring.IsArena ? 1 : TicksOf((int)EventRules!.Open!.StonesSeconds)) };
            }
        }
    }

    /// <summary>Remembers that <paramref name="unit"/> attacked just now, with its weapon or an ability.</summary>
    private void NoteAttack(EntityId unit)
    {
        if (_long != null && _unitsById.ContainsKey(unit))
        {
            _long.LastAttacks[unit.Value] = _tick;
        }
    }

    /// <summary>False when a ring is between the two: one of them stands in an arena and the other doesn't, or white stones protect either.</summary>
    /// <param name="from">Where it comes from when that is no Unit.</param>
    private bool MayHarm(EntityId source, Vector3? from, UnitState? target)
    {
        if (_long is not { Rings.Count: > 0 } state)
        {
            return true;
        }

        RingKind attacker = _unitsById.TryGetValue(source, out UnitState? unit) ? unit.Ring : from is Vector3 place && IsInArena(place) ? RingKind.Arena : RingKind.None;
        RingKind attacked = target?.Ring ?? RingKind.None;
        return attacker != RingKind.WhiteStones && attacked != RingKind.WhiteStones && (attacker == RingKind.Arena) == (attacked == RingKind.Arena);
    }

    /// <summary>True for a Cart among white stones: nobody touches it there.</summary>
    private bool IsShelteredAt(Vector3 position) => _long is { Rings.Count: > 0 } state && state.Rings.Exists(ring => !ring.IsArena && ring.Has(position));

    private bool IsInArena(Vector3 position) => _long is { Rings.Count: > 0 } state && state.Rings.Exists(ring => ring.IsArena && ring.Has(position));

    private void WalkLongEvents(IStateWalker walker)
    {
        if (_long == null)
        {
            return;
        }

        _long.Walk(walker);
        if (walker.IsReading)
        {
            MarkRings(_long);
        }
    }
}
