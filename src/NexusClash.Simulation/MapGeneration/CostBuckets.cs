using System.Collections.Generic;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// The open list of a <see cref="GroundDistanceField"/>: a priority queue for searches whose costs
/// rise by at most one <see cref="GroundDistanceField.DiagonalCost"/> a step. Every queued cost then
/// lies within that much of the cheapest, so one stack per cost, reused in a ring, replaces a heap.
/// </summary>
internal sealed class CostBuckets
{
    private const int Count = GroundDistanceField.DiagonalCost + 1;

    private readonly Stack<int>[] _buckets = new Stack<int>[Count];
    private int _cost = -1;
    private int _queued;

    public CostBuckets()
    {
        for (int i = 0; i < Count; i++)
        {
            _buckets[i] = new Stack<int>();
        }
    }

    /// <summary>
    /// Queues <paramref name="item"/>. The items a search starts from all have one cost; from then on
    /// <paramref name="cost"/> is at least the last one dequeued and at most a diagonal step above it.
    /// </summary>
    public void Enqueue(int item, int cost)
    {
        if (_cost < 0)
        {
            _cost = cost;
        }

        _buckets[cost % Count].Push(item);
        _queued++;
    }

    /// <summary>Takes an item of the least cost queued; items of equal cost come in no set order.</summary>
    public bool TryDequeue(out int item, out int cost)
    {
        if (_queued == 0)
        {
            item = 0;
            cost = 0;
            return false;
        }

        while (!_buckets[_cost % Count].TryPop(out item))
        {
            _cost++;
        }

        _queued--;
        cost = _cost;
        return true;
    }
}
