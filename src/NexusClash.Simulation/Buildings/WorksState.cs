using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What a building keeps for how it works beyond its recipe: its batches since the last free one, its upgrade, its long shift and its Tools.
/// The match walks each part only in a mode that has that rule, so that no other mode's hashes know of it.
/// </summary>
public sealed class WorksState
{
    private int _batches;
    private UpgradeKind _upgrade;
    private int _ticksClosed;
    private bool _isLongShift;
    private bool _usesTools;
    private int _toolBatches;
    private bool _hasToolsNow;
    private int _batchesSinceSaving;
    private UpgradeKind _planned;
    private bool _isOnStilts;

    /// <summary>How many batches it started with a good neighbour since the last one that was free.</summary>
    public int Batches { get => _batches; internal set => _batches = value; }

    /// <summary>What it was upgraded to, from the moment that was paid for; it can't be done again.</summary>
    public UpgradeKind Upgrade => _upgrade;

    /// <summary>What a home will be made once the Goods for it are there; none when nothing is planned.</summary>
    public UpgradeKind Planned { get => _planned; internal set => _planned = value; }

    /// <summary>True from the moment making it Bigger was paid for.</summary>
    public bool IsEnlarged => _upgrade == UpgradeKind.Bigger;

    /// <summary>True while it is being upgraded or is folded up: it makes, takes in and puts out nothing.</summary>
    public bool IsClosed => _ticksClosed > 0;

    /// <summary>True once it works as a Bigger one.</summary>
    public bool IsBigger => IsEnlarged && !IsClosed;

    /// <summary>True once it works as a Cleaner one.</summary>
    public bool IsCleaner => _upgrade == UpgradeKind.Cleaner && !IsClosed;

    public float SecondsClosed => TickRate.SecondsOf(_ticksClosed);

    /// <summary>True while its player has the crew work a long shift.</summary>
    public bool IsLongShift { get => _isLongShift; internal set => _isLongShift = value; }

    /// <summary>True while its player gives it Tools.</summary>
    public bool UsesTools { get => _usesTools; internal set => _usesTools = value; }

    /// <summary>True from the moment it was paid to stand on stilts. The match walks it only where ground closes.</summary>
    public bool IsOnStilts { get => _isOnStilts; internal set => _isOnStilts = value; }

    /// <summary>For how many more batches the Tools in use last.</summary>
    public int ToolBatches => _toolBatches;

    /// <summary>True when the batch at hand was started with Tools.</summary>
    public bool HasToolsNow => _hasToolsNow;

    /// <summary>True when a batch or a Unit got on in this tick. Set and read within a tick, so it is no part of the state.</summary>
    internal bool HasWorked { get; set; }

    /// <summary>True when Workers get its remedy before fighters. The match walks it only for a building with beds in a mode where people get hurt.</summary>
    public bool TreatsWorkersFirst { get; internal set; }

    /// <summary>How many batches a Cleaner building started since the last one that saved fuel.</summary>
    internal int BatchesSinceSaving { get => _batchesSinceSaving; set => _batchesSinceSaving = value; }

    /// <summary>Closes the building for <paramref name="seconds"/>, after which it works as <paramref name="upgrade"/> says.</summary>
    internal void Begin(UpgradeKind upgrade, int seconds)
    {
        _upgrade = upgrade;
        Close(seconds * TickRate.TicksPerSecond);
    }

    internal void Close(int ticks) => _ticksClosed = ticks;

    /// <summary>True in the last tick before it opens.</summary>
    internal bool IsAboutToOpen => _ticksClosed == 1;

    /// <summary>Takes <paramref name="seconds"/> off the time it is still closed, up to the last tick, which opens it.</summary>
    internal void HurryUp(float seconds) => _ticksClosed = SimMath.Max(1, _ticksClosed - (int)(seconds * TickRate.TicksPerSecond));

    /// <summary>One tick of the building work.</summary>
    internal void Tick() => _ticksClosed = SimMath.Max(0, _ticksClosed - 1);

    /// <summary>New Tools for the next <paramref name="batches"/>.</summary>
    internal void TakeTools(int batches) => _toolBatches = batches;

    /// <summary>A batch starts: it wears the Tools in use, or goes without.</summary>
    internal void StartBatch()
    {
        _hasToolsNow = _usesTools && _toolBatches > 0;
        _toolBatches -= _hasToolsNow ? 1 : 0;
    }

    /// <summary>What it keeps in a mode with an economy.</summary>
    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _batches);
        bool isEnlarged = IsEnlarged;
        walker.Walk(ref isEnlarged);
        _upgrade = !walker.IsReading ? _upgrade : isEnlarged ? UpgradeKind.Bigger : UpgradeKind.None;
        walker.Walk(ref _ticksClosed);
    }

    internal void WalkStilts(IStateWalker walker) => walker.Walk(ref _isOnStilts);

    /// <summary>What it keeps in a mode with long shifts, Tools and upgrades.</summary>
    internal void WalkWorkshop(IStateWalker walker)
    {
        int upgrade = (int)_upgrade;
        walker.Walk(ref upgrade);
        _upgrade = (UpgradeKind)upgrade;
        walker.Walk(ref _ticksClosed);
        walker.Walk(ref _isLongShift);
        walker.Walk(ref _usesTools);
        walker.Walk(ref _toolBatches);
        walker.Walk(ref _hasToolsNow);
        walker.Walk(ref _batchesSinceSaving);
        int planned = (int)_planned;
        walker.Walk(ref planned);
        _planned = (UpgradeKind)planned;
    }
}
