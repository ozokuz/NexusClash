using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Victory;

/// <summary>
/// Decides who is Defeated and when the match ends (the Match mode's seam). <see cref="Match"/> asks
/// it at the end of every Side phase, and at once after a Surrender or an HQ lost outside a tick.
/// </summary>
public interface IVictoryRule
{
    /// <summary>
    /// Looks at what happened since the last evaluation and Defeats Sides and ends the match through
    /// <paramref name="context"/>.
    /// </summary>
    void Evaluate(Match match, VictoryContext context);
}
