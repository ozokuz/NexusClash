using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Units;

/// <summary>
/// A Unit's Retrain Order: the building it trains at, the job it takes there, and how far its
/// training is. A Unit has one only while it carries out the Order.
/// </summary>
public sealed class RetrainState
{
    private int _building;
    private DefinitionId _to;
    private int _phase;
    private float _elapsed;
    private float _duration;

    internal RetrainState()
    {
    }

    internal RetrainState(EntityId building, DefinitionId to)
    {
        _building = building.Value;
        _to = to;
    }

    public EntityId Building => new(_building);

    /// <summary>The definition the Unit takes when its training ends.</summary>
    public DefinitionId To => _to;

    public RetrainPhase Phase { get => (RetrainPhase)_phase; internal set => _phase = (int)value; }

    public float Progress => Phase != RetrainPhase.Training ? 0f : _duration <= 0f ? 1f : SimMath.Clamp(_elapsed / _duration, 0f, 1f);

    public float RemainingSeconds => Phase == RetrainPhase.Training ? SimMath.Max(0f, _duration - _elapsed) : 0f;

    internal void StartTraining(float seconds)
    {
        Phase = RetrainPhase.Training;
        _elapsed = 0f;
        _duration = seconds;
    }

    /// <summary>Trains for <paramref name="seconds"/>; true once the training is done.</summary>
    internal bool Advance(float seconds)
    {
        _elapsed += seconds;
        return _elapsed >= _duration;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _building);
        walker.Walk(ref _to);
        walker.Walk(ref _phase);
        walker.Walk(ref _elapsed);
        walker.Walk(ref _duration);
    }
}
