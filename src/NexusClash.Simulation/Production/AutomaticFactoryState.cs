using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>
/// An automatic factory's cycle (Metal Factory, Munitions Factory): it charges the recipe's inputs
/// when a cycle starts and deposits the output when it ends, then starts the next. Its times are at
/// full speed: a crew makes them pass faster or slower.
/// </summary>
public sealed class AutomaticFactoryState
{
    private bool _isPaused;
    private bool _isProducing;
    private float _elapsed;
    private float _duration;
    private ProductionBlock _block;
    private GoodAmounts _missing;

    /// <summary>One bit for each Side whose Hero spoiled the next batch.</summary>
    private int _spoiledBy;

    /// <summary>A paused factory finishes nothing and starts nothing; a running cycle keeps its progress.</summary>
    public bool IsPaused => _isPaused;

    public bool IsProducing => _isProducing;
    public float Elapsed => _elapsed;
    public float Duration => _duration;
    public float Progress => !_isProducing || _duration <= 0f ? 0f : SimMath.Clamp(_elapsed / _duration, 0f, 1f);
    public float RemainingSeconds => _isProducing ? SimMath.Max(0f, _duration - _elapsed) : 0f;

    /// <summary>Why the next cycle could not start the last time the factory tried, or why the running one stands still.</summary>
    public ProductionBlock Block => _block;

    /// <summary>The inputs the Side lacked, when <see cref="Block"/> is <see cref="ProductionBlock.MissingGoods"/>.</summary>
    public GoodAmounts Missing => _missing;

    /// <summary>True when the next batch it finishes gives nothing (<see cref="Definitions.SpoilBatch"/>).</summary>
    internal bool IsSpoiled => _spoiledBy != 0;

    internal bool IsSpoiledBy(SideId side) => (_spoiledBy & (1 << (int)side)) != 0;

    internal void Spoil(SideId by) => _spoiledBy |= 1 << (int)by;

    /// <summary>A batch is done: true when it gives nothing. The one after it is good again.</summary>
    internal bool TakeSpoiled()
    {
        bool isSpoiled = IsSpoiled;
        _spoiledBy = 0;
        return isSpoiled;
    }

    internal void SetPaused(bool paused) => _isPaused = paused;

    internal void SetBlock(ProductionBlock block, GoodAmounts missing)
    {
        _block = block;
        _missing = block == ProductionBlock.MissingGoods ? missing : default;
    }

    internal void Start(float duration)
    {
        _isProducing = true;
        _duration = duration;
        _elapsed = 0f;
        SetBlock(ProductionBlock.None, default);
    }

    /// <summary>Advances the running cycle by <paramref name="tickSeconds"/> at full speed; true when it finished this tick.</summary>
    internal bool Advance(float tickSeconds)
    {
        _elapsed += tickSeconds;
        if (_elapsed < _duration)
        {
            return false;
        }

        _isProducing = false;
        _elapsed = 0f;
        _duration = 0f;
        return true;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isPaused);
        walker.Walk(ref _isProducing);
        walker.Walk(ref _elapsed);
        walker.Walk(ref _duration);
        int block = (int)_block;
        walker.Walk(ref block);
        _block = (ProductionBlock)block;
        ProductionWalks.Walk(walker, ref _missing);
        walker.Walk(ref _spoiledBy);
    }
}

