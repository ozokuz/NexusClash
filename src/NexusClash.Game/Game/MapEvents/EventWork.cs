using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.MapEvents;

/// <summary>What the selected Workers can be sent to do at an open Map event: by a button of its board or a right-click on its place.</summary>
public abstract record EventWork
{
    /// <summary>Which event; none for the open one.</summary>
    public EntityId At { get; init; }
}

/// <summary>Bring <paramref name="Good"/> from the Stockpile, trip after trip.</summary>
public sealed record BringWork(DefinitionId Good) : EventWork
{
    public BringWork(DefinitionId good, EntityId at)
        : this(good) => At = at;
}

/// <summary>Feed beasts, each Worker another one.</summary>
/// <param name="Beast">Only this one, by its number; negative for whichever are near and follow nobody of the Team.</param>
/// <param name="Food">Which food, by its number; negative for the cheapest that will do.</param>
public sealed record FeedWork(int Beast = -1, int Food = -1) : EventWork;

/// <summary>Carry home what there is at <paramref name="Spot"/>, trip after trip.</summary>
public sealed record FetchWork(int Spot, DefinitionId Good) : EventWork;

/// <summary>Go to <paramref name="Spot"/> of the contest and stay.</summary>
/// <param name="Does">What one does there, as in "hold this stake".</param>
/// <param name="TakesFighters">True when anybody who fights or works can go, Heroes too, and not only Workers.</param>
public sealed record AttendWork(int Spot, string Does, bool TakesFighters = false) : EventWork;
