using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>
/// A Production building's Production queue: one active build and the Units waiting behind it, first in
/// first out. Waiting entries hold neither a Unit cap slot nor Goods; a build takes both when it starts.
/// </summary>
public sealed class ProductionBuildingState
{
    private readonly List<DefinitionId> _waiting = new();
    private bool _hasActiveBuild;
    private DefinitionId _activeUnit;
    private float _elapsed;
    private float _duration;
    private bool _isPaused;
    private ProductionBlock _block;
    private GoodAmounts _missing;

    /// <summary>The Units waiting to start, in order.</summary>
    public IReadOnlyList<DefinitionId> Waiting => _waiting;

    public bool HasActiveBuild => _hasActiveBuild;

    /// <summary>The Unit being built; meaningless without an active build.</summary>
    public DefinitionId ActiveUnit => _activeUnit;

    public float Elapsed => _elapsed;
    public float Duration => _duration;
    public float Progress => !_hasActiveBuild || _duration <= 0f ? 0f : SimMath.Clamp(_elapsed / _duration, 0f, 1f);
    public float RemainingSeconds => _hasActiveBuild ? SimMath.Max(0f, _duration - _elapsed) : 0f;

    /// <summary>A paused factory holds its queue: the active build stops and nothing new starts. Nothing is refunded.</summary>
    public bool IsPaused => _isPaused;

    /// <summary>Why the first waiting Unit could not start the last time the factory tried.</summary>
    public ProductionBlock Block => _block;

    /// <summary>The Goods the Side lacked for the first waiting Unit, when <see cref="Block"/> is <see cref="ProductionBlock.MissingGoods"/>.</summary>
    public GoodAmounts Missing => _missing;

    internal void Enqueue(DefinitionId unit) => _waiting.Add(unit);

    internal bool RemoveWaiting(int index)
    {
        if (index < 0 || index >= _waiting.Count)
        {
            return false;
        }

        _waiting.RemoveAt(index);
        if (_waiting.Count == 0)
        {
            SetBlock(ProductionBlock.None, default);
        }

        return true;
    }

    internal void SetPaused(bool paused) => _isPaused = paused;

    internal void SetBlock(ProductionBlock block, GoodAmounts missing)
    {
        _block = block;
        _missing = block == ProductionBlock.MissingGoods ? missing : default;
    }

    internal DefinitionId StartNext(float duration)
    {
        DefinitionId next = _waiting[0];
        _waiting.RemoveAt(0);
        _hasActiveBuild = true;
        _activeUnit = next;
        _duration = duration;
        _elapsed = 0f;
        SetBlock(ProductionBlock.None, default);
        return next;
    }

    /// <summary>Advances the active build; true when it finished this tick.</summary>
    internal bool Advance(float tickSeconds)
    {
        _elapsed += tickSeconds;
        return _elapsed >= _duration;
    }

    /// <summary>Ends the active build (finished or lost with the factory) and returns its Unit.</summary>
    internal DefinitionId EndActiveBuild()
    {
        DefinitionId unit = _activeUnit;
        _hasActiveBuild = false;
        _activeUnit = default;
        _elapsed = 0f;
        _duration = 0f;
        return unit;
    }

    internal void ClearWaiting() => _waiting.Clear();

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _hasActiveBuild);
        if (_hasActiveBuild)
        {
            walker.Walk(ref _activeUnit);
        }
        else
        {
            _activeUnit = default;
        }

        walker.Walk(ref _elapsed);
        walker.Walk(ref _duration);
        walker.Walk(ref _isPaused);
        int block = (int)_block;
        walker.Walk(ref block);
        _block = (ProductionBlock)block;
        ProductionWalks.Walk(walker, ref _missing);
        int count = _waiting.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _waiting.Clear();
            for (int i = 0; i < count; i++)
            {
                DefinitionId unit = default;
                walker.Walk(ref unit);
                _waiting.Add(unit);
            }

            return;
        }

        for (int i = 0; i < count; i++)
        {
            DefinitionId unit = _waiting[i];
            walker.Walk(ref unit);
        }
    }
}
