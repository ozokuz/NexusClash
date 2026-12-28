using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Units;

/// <summary>
/// A Unit's Order queue: the Orders it carries out one after another once its current Order is
/// done. Simulation state: part of the state hash and of keyframes.
/// </summary>
public sealed class UnitOrderQueue
{
    private readonly List<QueuedOrder> _entries = new();

    /// <summary>The waiting Orders, next first.</summary>
    public IReadOnlyList<QueuedOrder> Entries => _entries;

    public int Count => _entries.Count;

    /// <summary>The last waiting Order, or null when the queue is empty.</summary>
    public QueuedOrder? Last => _entries.Count > 0 ? _entries[^1] : null;

    public void Append(QueuedOrder order) => _entries.Add(order);

    /// <summary>Puts <paramref name="order"/> in front of every waiting Order, to be carried out next.</summary>
    public void Prepend(QueuedOrder order) => _entries.Insert(0, order);

    public void Clear() => _entries.Clear();

    /// <summary>Takes the next Order off the front of the queue.</summary>
    public bool TryTakeNext(out QueuedOrder order)
    {
        if (_entries.Count == 0)
        {
            order = default;
            return false;
        }

        order = _entries[0];
        _entries.RemoveAt(0);
        return true;
    }

    /// <summary>Takes every waiting Order out, leaving the queue empty; <see cref="Restore"/> puts them back.</summary>
    public QueuedOrder[] TakeAll()
    {
        QueuedOrder[] taken = [.. _entries];
        _entries.Clear();
        return taken;
    }

    public void Restore(IEnumerable<QueuedOrder> orders)
    {
        _entries.Clear();
        _entries.AddRange(orders);
    }

    internal void Walk(IStateWalker walker)
    {
        int count = _entries.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _entries.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            QueuedOrder entry = walker.IsReading ? default : _entries[i];
            int kind = (int)entry.Kind;
            Vector3 point = entry.Point;
            int target = entry.Target.Value;
            float stopping = entry.StoppingDistance;
            walker.Walk(ref kind);
            walker.Walk(ref point);
            walker.Walk(ref target);
            walker.Walk(ref stopping);
            string definition = entry.Definition?.Value ?? string.Empty;
            walker.Walk(ref definition);
            int from = entry.From.Value;
            if ((UnitOrderKind)kind == UnitOrderKind.Carry)
            {
                walker.Walk(ref from);
            }

            int spot = entry.Spot;
            if ((UnitOrderKind)kind is UnitOrderKind.AttendEvent or UnitOrderKind.FetchFromEvent)
            {
                walker.Walk(ref spot);
            }

            ClearArea area = entry.Area;
            if ((UnitOrderKind)kind == UnitOrderKind.Clear)
            {
                Match.WalkArea(walker, ref area);
            }

            if (walker.IsReading)
            {
                _entries.Add(new QueuedOrder((UnitOrderKind)kind, point, new EntityId(target), stopping,
                    definition.Length == 0 ? null : new DefinitionId(definition))
                {
                    From = new EntityId(from),
                    Spot = spot,
                    Area = area,
                });
            }
        }
    }
}
