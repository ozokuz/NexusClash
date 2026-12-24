using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>A building's countdown to the next Unit it brings. How long one takes and which Unit comes is in its <see cref="Definitions.ArrivalRecord"/>.</summary>
public sealed class ArrivalState
{
    private float _elapsed;

    /// <summary>Seconds counted towards the next arrival; kept while the countdown is paused.</summary>
    public float Elapsed => _elapsed;

    /// <summary>Advances the countdown; true when it reached <paramref name="seconds"/>, which starts it over.</summary>
    internal bool Advance(float tickSeconds, float seconds)
    {
        _elapsed += tickSeconds;
        if (_elapsed < seconds)
        {
            return false;
        }

        _elapsed = 0f;
        return true;
    }

    internal void Walk(IStateWalker walker) => walker.Walk(ref _elapsed);
}
