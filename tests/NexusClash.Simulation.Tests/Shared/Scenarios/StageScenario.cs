using System;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// One named entry of <see cref="StageScenarios.All"/>: how to declare the stage and how much match
/// time a run of it plays.
/// </summary>
/// <param name="Name">The stage's name, stable for profiler output.</param>
/// <param name="Seconds">The match time a run plays.</param>
/// <param name="Declare">Declares the stage with its defaults; each call starts a fresh declaration.</param>
internal sealed record StageScenario(string Name, float Seconds, Func<ScenarioBuilder> Declare)
{
    /// <summary>
    /// Builds a fresh match of the stage and plays its <see cref="Seconds"/>, or at most
    /// <paramref name="maxSeconds"/>; returns the staged match.
    /// </summary>
    public StagedMatch Play(float maxSeconds = float.MaxValue)
    {
        StagedMatch staged = Declare().Build();
        staged.RunFor(Math.Min(Seconds, maxSeconds));
        return staged;
    }

    public override string ToString() => Name;
}
