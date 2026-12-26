using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Production;

/// <summary>
/// An automatic factory's cycle (Metal Factory, Munitions Factory): it charges the recipe's inputs
/// when a cycle starts and deposits the outputs when it ends, then starts the next. Its cycle times are at
/// full speed: a crew makes them pass faster or slower. One of the building's recipes is active; switching
/// to another loses the running cycle and takes a while, always at the same speed.
/// </summary>
public sealed class AutomaticFactoryState
{
    private DefinitionId? _recipe;
    private float _switchSecondsLeft;
    private bool _isPaused;
    private bool _isProducing;
    private float _elapsed;
    private float _duration;
    private ProductionBlock _block;
    private GoodAmounts _missing;
    private float _harvests;
    private bool _isTired;

    /// <summary>The recipe it runs, or is being set up for while <see cref="IsSwitching"/>; null when the building has none.</summary>
    public DefinitionId? Recipe => _recipe;

    /// <summary>True while it is being set up for <see cref="Recipe"/>: no cycle runs or starts.</summary>
    public bool IsSwitching => _switchSecondsLeft > 0f;

    public float SwitchSecondsLeft => _switchSecondsLeft;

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
    public ProductionBlock Block => IsSwitching ? ProductionBlock.Switching : _block;

    /// <summary>The inputs the Side lacked, when <see cref="Block"/> is <see cref="ProductionBlock.MissingGoods"/>.</summary>
    public GoodAmounts Missing => _missing;

    /// <summary>True for a tired field (<see cref="FieldRecord"/>): its harvests are smaller until it has rested in full.</summary>
    public bool IsTired => _isTired;

    /// <summary>How tired <paramref name="field"/>, its own, is, from 0 for a rested one to 1.</summary>
    internal float TirednessOf(FieldRecord field) => SimMath.Clamp(_harvests / field.CyclesUntilTired, 0f, 1f);

    /// <summary>Counts a harvest of <paramref name="field"/>, which tires it when that was one too many.</summary>
    internal void Tire(FieldRecord field)
    {
        _harvests = SimMath.Min(_harvests + 1f, field.CyclesUntilTired);
        _isTired |= _harvests >= field.CyclesUntilTired;
    }

    /// <summary>Lets <paramref name="field"/> lie for <paramref name="seconds"/>.</summary>
    internal void Rest(FieldRecord field, float seconds)
    {
        _harvests = SimMath.Max(0f, _harvests - field.CyclesUntilTired * seconds / field.RestSeconds);
        _isTired &= _harvests > 0f;
    }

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

    /// <summary>Makes <paramref name="recipe"/> the active one after <paramref name="seconds"/>. The cycle it was on is lost with what went into it.</summary>
    internal void SwitchTo(DefinitionId recipe, float seconds)
    {
        _recipe = recipe;
        _switchSecondsLeft = seconds;
        EndCycle();
        SetBlock(ProductionBlock.None, default);
    }

    /// <summary>Takes <paramref name="recipe"/> from the next cycle on; the running one goes on to its end.</summary>
    internal void GoOnWith(DefinitionId recipe) => _recipe = recipe;

    /// <summary>Closes it: the cycle it was on is lost with what went into it.</summary>
    internal void Close()
    {
        EndCycle();
        SetBlock(ProductionBlock.Closed, default);
    }

    /// <summary>Brings a running switch nearer its end by <paramref name="tickSeconds"/>.</summary>
    internal void AdvanceSwitch(float tickSeconds) => _switchSecondsLeft = SimMath.Max(0f, _switchSecondsLeft - tickSeconds);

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

        EndCycle();
        return true;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _recipe);
        walker.Walk(ref _switchSecondsLeft);
        walker.Walk(ref _isPaused);
        walker.Walk(ref _isProducing);
        walker.Walk(ref _elapsed);
        walker.Walk(ref _duration);
        int block = (int)_block;
        walker.Walk(ref block);
        _block = (ProductionBlock)block;
        ProductionWalks.Walk(walker, ref _missing);
        walker.Walk(ref _harvests);
        walker.Walk(ref _isTired);
        walker.Walk(ref _spoiledBy);
    }

    private void EndCycle()
    {
        _isProducing = false;
        _elapsed = 0f;
        _duration = 0f;
    }
}

