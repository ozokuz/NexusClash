using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>
/// A building's countdown to the next Unit it brings, and whether it pays to have it sooner. How long one takes,
/// which Unit comes and the price are in its <see cref="Definitions.ArrivalRecord"/>.
/// </summary>
public sealed class ArrivalState
{
    private float _elapsed;
    private bool _paysOff;
    private bool _isPaid;

    /// <summary>Seconds counted towards the next arrival; kept while the countdown is paused.</summary>
    public float Elapsed => _elapsed;

    /// <summary>True while its player leaves it to pay the price by itself, as it does from the start.</summary>
    public bool PaysByItself { get => !_paysOff; internal set => _paysOff = !value; }

    /// <summary>True once the price was paid in this countdown; it is taken once in each.</summary>
    public bool IsPaid => _isPaid;

    /// <summary>Advances the countdown; true when it reached <paramref name="seconds"/>, which starts it over.</summary>
    internal bool Advance(float tickSeconds, float seconds)
    {
        _elapsed += tickSeconds;
        if (_elapsed < seconds)
        {
            return false;
        }

        _elapsed = 0f;
        _isPaid = false;
        return true;
    }

    /// <summary>The price was paid: <paramref name="timeCut"/> of what is left of <paramref name="seconds"/> goes.</summary>
    internal void Pay(float seconds, float timeCut)
    {
        _elapsed += SimMath.Max(0f, seconds - _elapsed) * timeCut;
        _isPaid = true;
    }

    /// <summary>Somebody is at the door: the countdown is as good as over.</summary>
    internal void Hurry(float seconds) => _elapsed = SimMath.Max(_elapsed, seconds);

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _elapsed);
        walker.Walk(ref _paysOff);
        walker.Walk(ref _isPaid);
    }
}
