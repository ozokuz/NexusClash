using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// Runs independent, pure work items (Map generation, navmesh builds) on every core and hands the
/// results back in item order, so a test that sweeps many seeds can still assert on each result in
/// turn. xUnit only runs test classes in parallel, so without this one many-seed test sets the
/// suite's wall time on its own.
/// </summary>
internal static class ParallelWork
{
    public static TResult[] Run<TItem, TResult>(IReadOnlyList<TItem> items, Func<TItem, TResult> work)
    {
        var results = new TResult[items.Count];
        Parallel.For(0, items.Count, i => results[i] = work(items[i]));
        return results;
    }
}
