using System.Collections.Generic;
using NexusClash.Match;

namespace NexusClash.Entities.Robots;

/// <summary>
/// A Robot's Order queue: the Orders it carries out one after another once its current Order is
/// done. Simulation state: part of the state hash and of Replay keyframes.
/// </summary>
public sealed partial class RobotOrderQueue
{
    private readonly List<QueuedOrder> entries = new();

    /// <summary>The waiting Orders, next first.</summary>
    public IReadOnlyList<QueuedOrder> Entries => entries;

    public int Count => entries.Count;

    /// <summary>The last waiting Order, or null when the queue is empty.</summary>
    public QueuedOrder? Last => entries.Count > 0 ? entries[^1] : null;

    public void Append(QueuedOrder order) => entries.Add(order);

    /// <summary>Puts <paramref name="order"/> in front of every waiting Order, to be carried out next.</summary>
    public void Prepend(QueuedOrder order) => entries.Insert(0, order);

    public void Clear() => entries.Clear();

    /// <summary>Takes the next Order off the front of the queue.</summary>
    public bool TryTakeNext(out QueuedOrder order)
    {
        if (entries.Count == 0)
        {
            order = default;
            return false;
        }

        order = entries[0];
        entries.RemoveAt(0);
        return true;
    }

    /// <summary>Takes every waiting Order out, leaving the queue empty; <see cref="Restore"/> puts them back.</summary>
    internal QueuedOrder[] TakeAll()
    {
        QueuedOrder[] taken = [.. entries];
        entries.Clear();
        return taken;
    }

    internal void Restore(IEnumerable<QueuedOrder> orders)
    {
        entries.Clear();
        entries.AddRange(orders);
    }

    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(entries.Count);
        foreach (QueuedOrder entry in entries)
        {
            hasher.Add((int)entry.Kind);
            hasher.Add(entry.Point);
            hasher.Add(entry.Target);
            hasher.Add(entry.StoppingDistance);
        }
    }
}
