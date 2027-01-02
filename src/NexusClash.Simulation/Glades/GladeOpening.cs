using System;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// One way to open the Cover of a Glade, as numbers. Each kind is a record of its own in Glades/Openings that does it by itself: it works at a <see cref="GladeLane"/>, and may go on alone once it began. A Cover that does
/// something else, such as growing back, gets it here as well.
/// </summary>
public abstract record GladeOpening
{
    public required DefinitionId Id { get; init; }

    /// <summary>What one Worker brings for a lane before anybody can begin; null when hands are enough.</summary>
    public GoodAmount? Price { get; init; }

    /// <summary>True when what it opened stays open where a Storm closes the Cover again (<see cref="GladeCoverRecord.ClosesInStorm"/>).</summary>
    public bool HoldsOpen { get; init; }

    /// <summary>What comes out of the Cover with it; null for nothing.</summary>
    internal virtual GoodAmount? Gives => null;

    /// <summary>True when it is about the gate in the Cover, not about a lane.</summary>
    internal virtual bool IsAtGate => false;

    /// <summary>One tick of <paramref name="workers"/> Workers at the front of <paramref name="lane"/>.</summary>
    internal abstract void Work(IGladeHost host, GladeState glade, GladeLane lane, int workers);

    /// <summary>One tick of a lane that needs nobody any more (<see cref="GladeLane.GoesOnAlone"/>).</summary>
    internal virtual void GoOn(IGladeHost host, GladeState glade, GladeLane lane)
    {
    }

    internal abstract void RequireSane(string owner);

    private protected static void Require(bool isSane, string owner)
    {
        if (!isSane)
        {
            throw new ArgumentException($"A way to open {owner} has a number that makes no sense.");
        }
    }
}

/// <summary>What openings may ask the match to do (Match.GladeCovers.cs).</summary>
internal interface IGladeHost
{
    /// <summary>How many ticks it takes at least to get into <paramref name="glade"/>, whichever way.</summary>
    int LeastTicksToOpen(GladeState glade);

    /// <summary>How many Workers can work at one lane at once.</summary>
    int MostAtLane { get; }

    /// <summary>Takes the Cover off <paramref name="cell"/>: one walks and sees through from the end of the tick on.</summary>
    void Clear(GladeState glade, int cell);

    /// <summary>Opens the gate in the Cover for <paramref name="side"/>, which knows of it at once: that isn't taking it down.</summary>
    void OpenGate(GladeState glade, SideId side);

    /// <summary>Gives <paramref name="side"/> what came out of the Cover: it lies there, or where Goods have no place goes into the Stockpile.</summary>
    void GiveFromCover(SideId side, GoodAmount goods, Vector3 at);

    /// <summary>Lets every Side hear a blast at <paramref name="at"/>.</summary>
    void SoundBlast(SideId side, Vector3 at);
}
