using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>What one Good gains or loses a minute by a job.</summary>
internal readonly record struct Pace(int Good, double PerMinute);

/// <summary>
/// Work that a building gives: what each Worker in it brings and uses up a minute. One that runs by itself counts as a single pair of hands
/// that costs nobody.
/// </summary>
/// <param name="Side">The Side whose Workers can do it.</param>
/// <param name="Building">The building; none for one that isn't there yet.</param>
/// <param name="Paces">What each Worker brings and uses.</param>
/// <param name="Freight">What the way of that costs a minute.</param>
/// <param name="Most">How many Workers find work.</param>
/// <param name="RunsItself">True when it needs no Workers.</param>
internal sealed record Job(SideId Side, EntityId Building, IReadOnlyList<Pace> Paces, double Freight, int Most, bool RunsItself)
{
    /// <summary>True for a factory that takes a crew, also while it runs without one.</summary>
    public bool HasCrew { get; init; }

    /// <summary>What each Worker costs a minute in the patience all Sides share (<see cref="PatienceDirector"/>), in Credits.</summary>
    public double Toll { get; init; }

    /// <summary>The same work at <paramref name="speed"/>, a share of the usual.</summary>
    public Job At(double speed)
    {
        List<Pace> paces = new(Paces.Count);
        foreach (Pace pace in Paces)
        {
            paces.Add(pace with { PerMinute = pace.PerMinute * speed });
        }

        return this with { Paces = paces, Freight = Freight * speed, Toll = Toll * speed };
    }
}
