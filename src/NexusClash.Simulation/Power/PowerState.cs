using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Power;

/// <summary>What a building keeps from tick to tick in a Match mode with power. Its network isn't part of it: that is worked out from where the buildings stand.</summary>
public sealed class PowerState
{
    /// <summary>The <see cref="Share"/> of a building that gets all it wants.</summary>
    public const int Full = 1000;

    private int _circuit;
    private int _share;
    private int _charge;
    private bool _isLit;
    private bool _isCold;
    private int _wheelTicks;

    /// <summary>The circuit its player put it on.</summary>
    public PowerCircuit Circuit { get => (PowerCircuit)_circuit; internal set => _circuit = (int)value; }

    /// <summary>How much of what it wants its network gives it, in thousandths. One with nothing to do now has the share it would get.</summary>
    public int Share { get => _share; internal set => _share = value; }

    /// <summary>What an Accumulator has in it: units of power for one tick.</summary>
    public int Charge { get => _charge; internal set => _charge = value; }

    /// <summary>True while the fire of a Generator burns.</summary>
    public bool IsLit => _isLit;

    /// <summary>True for a Generator whose fire went out: it needs a cold start. A new one takes fire from its first fuel.</summary>
    public bool IsCold => _isCold;

    /// <summary>How long Workers have turned the wheel of a cold one without a break, in ticks.</summary>
    public int WheelTicks { get => _wheelTicks; internal set => _wheelTicks = value; }

    /// <summary>What it uses, looked up once, and again when it gets another Side. No part of the state.</summary>
    internal PowerUseRecord? Use { get; set; }

    /// <summary>Notes whether the fire burnt this tick. One that stops burning leaves the Generator cold.</summary>
    internal void Tend(bool burns)
    {
        _isCold |= _isLit && !burns;
        _isLit = burns;
    }

    /// <summary>The wheel turns by itself again: the next fuel lights it.</summary>
    internal void EndColdStart()
    {
        _isCold = false;
        _wheelTicks = 0;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _circuit);
        walker.Walk(ref _share);
        walker.Walk(ref _charge);
        walker.Walk(ref _isLit);
        walker.Walk(ref _isCold);
        walker.Walk(ref _wheelTicks);
    }
}

/// <summary>A Worker on its way to the wheel of a cold Generator, or at it.</summary>
/// <param name="Served">The HQ or Depot it hauled for or the Cart it pulled before; none when it did neither.</param>
internal readonly record struct WheelJob(EntityId Unit, EntityId Generator, EntityId Served)
{
    internal static WheelJob Walk(IStateWalker walker, WheelJob job)
    {
        int unit = job.Unit.Value;
        int generator = job.Generator.Value;
        int served = job.Served.Value;
        walker.Walk(ref unit);
        walker.Walk(ref generator);
        walker.Walk(ref served);
        return new WheelJob(new EntityId(unit), new EntityId(generator), new EntityId(served));
    }
}
