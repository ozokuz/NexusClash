using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades.Relics;

/// <summary>
/// Once in a Weather cycle its owner stops everything within <paramref name="Cells"/> cells of a place for <paramref name="Seconds"/> seconds, friend and rival: nobody there moves or works, nothing takes damage and no clock of a Glade runs.
/// The owner's HQ stands still for as long, and everybody hears of it.
/// </summary>
public sealed record StopTime(int Cells, int Seconds) : RelicPower
{
    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Weather != null && Cells >= 1 && Seconds >= 1, owner);
}

/// <summary>Its owner plays <paramref name="Card"/> on a Good of the Market, once in <paramref name="EverySeconds"/>. The owner's HQ stands still while the card works.</summary>
public sealed record PlayOnGood(CardRecord Card, int EverySeconds) : RelicPower
{
    internal override CardRecord? Plays => Card;

    internal override void RequireSane(string owner, MatchModeRecord mode)
    {
        Card.RequireSane(owner);
        Require(mode.Economy != null && Card is { Target: CardTargetKind.Good, Seconds: > 0 } && EverySeconds >= Card.Seconds, owner);
    }
}

/// <summary>A place where everything stands still until <paramref name="Until"/>.</summary>
internal readonly record struct StoppedTime(Vector3 Position, float Radius, long Until)
{
    public static StoppedTime Walk(IStateWalker walker, StoppedTime stopped)
    {
        Vector3 position = stopped.Position;
        float radius = stopped.Radius;
        long until = stopped.Until;
        walker.Walk(ref position);
        walker.Walk(ref radius);
        walker.Walk(ref until);
        return new StoppedTime(position, radius, until);
    }
}
