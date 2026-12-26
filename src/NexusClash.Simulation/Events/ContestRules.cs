using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events;

/// <summary>
/// What one does at a Map event and who comes first, as numbers. Each kind is a record of its own here with a <see cref="Contest"/> that plays it, together in one file in Events/Contests; nothing else asks which kind it is.
/// </summary>
public abstract record ContestRules
{
    /// <summary>The contest before anything is drawn: what a Keyframe is read into, too.</summary>
    internal abstract Contest Create();

    /// <summary>True when it could be held now. Asked when an event is planned, long before its Call.</summary>
    internal virtual bool CanOpen(IEventHost host) => true;

    internal abstract void RequireSane(string owner, MatchModeRecord mode);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"The contest of {owner} has a number that makes no sense.");
        }
    }
}
