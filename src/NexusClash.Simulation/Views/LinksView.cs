using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>What moves Goods between two ends without a road, as a viewer knows it: its Team's with all about it, a rival's hoist or balloon where it sees that, and a rival's pipe only while its trench is open, as far as it sees that.</summary>
/// <param name="From">Where the older end is: the crane of a hoist. Of a rival's trench, From and To are where the part begins and ends that the viewer sees.</param>
/// <param name="Share">How far over what carries is, from 0 at <paramref name="From"/> to 1 at <paramref name="To"/>.</param>
/// <param name="Load">What is on its way; null for nothing, and always for a pipe.</param>
/// <param name="Trouble">What keeps it from moving anything; null when nothing does. A viewer of another Team learns only what it can see.</param>
/// <param name="SecondsLeft">How long that lasts, for a trench and a balloon that was shot down; 0 otherwise.</param>
public sealed record LinkView(EntityId Id, SideId Side, LinkKind Kind, Vector3 From, Vector3 To, float Share, GoodAmount? Load, LinkTrouble? Trouble, int SecondsLeft)
{
    /// <summary>Where a balloon is while it flies; null for one on the ground, and for anything else.</summary>
    public Vector3? InAir { get; init; }

    public int Hp { get; init; }
    public int MaxHp { get; init; }

    /// <summary>What only its own Team knows; null for a rival's.</summary>
    public LinkDetail? Detail { get; init; }
}

/// <summary>What the Team of a link knows of it besides: which buildings it joins, what a pipe is for, and what it brought.</summary>
/// <param name="Good">What a pipe is for; null for one that nobody chose a Good for, and for what carries anything.</param>
/// <param name="ToA">What came to the older end in the last whole cycle, or since the start in the first.</param>
public sealed record LinkDetail(EntityId A, EntityId B, DefinitionId? Good, int ToA, int ToB)
{
    /// <summary>What flows through a pipe could be, while nobody has chosen.</summary>
    public ValueList<DefinitionId> Choices { get; init; } = [];

    /// <summary>The buildings that a pipe joins; none for anything else.</summary>
    public EntityId HostA { get; init; }
    public EntityId HostB { get; init; }
}
