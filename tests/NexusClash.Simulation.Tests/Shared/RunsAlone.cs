using System;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The tests that count allocated bytes; xUnit runs them one at a time once every other test is done.
/// The runtime hands a thread its memory in chunks of some 8 KB, and a garbage collection counts the
/// unused rest of a chunk as allocated. Any other test's allocations can set one off, and code that
/// allocates nothing then measures a few KB.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RunsAlone
{
    public const string Name = "Runs alone";

    /// <summary>The bytes this thread allocates in <paramref name="work"/>.</summary>
    public static long BytesAllocatedBy(Action work)
    {
        // Collected first, so that nothing left over from earlier tests makes a collection due during the work.
        GC.Collect();
        long before = GC.GetAllocatedBytesForCurrentThread();
        work();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
