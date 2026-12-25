using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Oaths;

/// <summary>
/// Where one Side stands with its Oaths: those it is offered, or the one it swore with its progress and time
/// left, how its last one ended, and how long it is still weakened by a broken one. Times are whole ticks.
/// </summary>
public sealed class SideOaths
{
    private readonly List<DefinitionId> _offers = [];
    private DefinitionId? _sworn;
    private DefinitionId? _last;
    private bool _lastKept;
    private int _ticksLeft;
    private int _count;
    private int _heldTicks;
    private bool _lostUnit;
    private int _restTicks;
    private int _weakTicks;

    /// <summary>The Oaths it may choose from, in the order they were drawn; empty while one is sworn and for a while after.</summary>
    public IReadOnlyList<DefinitionId> Offers => _offers;

    /// <summary>The Oath it swore; null without one.</summary>
    public DefinitionId? Sworn => _sworn;

    /// <summary>The Oath that ended last; null before the first.</summary>
    public DefinitionId? Last => _last;

    /// <summary>True when it kept the <see cref="Last"/> one.</summary>
    public bool LastKept => _lastKept;

    /// <summary>How long it has left to keep its Oath.</summary>
    public int TicksLeft => _ticksLeft;

    /// <summary>What it has done for its Oath so far; for <see cref="OathTask.HoldGround"/> the Combat units in place now, for <see cref="OathTask.LoseNobody"/> 1 once it hurt an enemy.</summary>
    public int Count { get => _count; internal set => _count = value; }

    /// <summary>How long enough Combat units have been in place without a break.</summary>
    public int HeldTicks { get => _heldTicks; internal set => _heldTicks = value; }

    /// <summary>The time until it is offered new Oaths; 0 while it is offered some or has sworn one.</summary>
    public int RestTicks => _restTicks;

    /// <summary>How long its Units still deal less damage.</summary>
    public int WeakTicks { get => _weakTicks; internal set => _weakTicks = value; }

    /// <summary>True when it lost a Unit since it swore.</summary>
    internal bool LostUnit { get => _lostUnit; set => _lostUnit = value; }

    internal void Offer(DefinitionId oath) => _offers.Add(oath);

    internal void Swear(OathRecord oath)
    {
        _offers.Clear();
        _sworn = oath.Id;
        _ticksLeft = TicksOf(oath.Seconds);
        _count = 0;
        _heldTicks = 0;
        _lostUnit = false;
    }

    internal void End(bool kept, int restTicks)
    {
        _last = _sworn;
        _lastKept = kept;
        _sworn = null;
        _ticksLeft = 0;
        _restTicks = restTicks;
    }

    internal void PassTime()
    {
        _ticksLeft = SimMath.Max(0, _ticksLeft - 1);
        _restTicks = SimMath.Max(0, _restTicks - 1);
        _weakTicks = SimMath.Max(0, _weakTicks - 1);
    }

    /// <summary>A Defeated Side has nothing left to swear, keep or break.</summary>
    internal void Clear()
    {
        _offers.Clear();
        _sworn = null;
        _last = null;
        _ticksLeft = 0;
        _restTicks = 0;
        _weakTicks = 0;
    }

    /// <summary>The whole ticks in <paramref name="seconds"/>.</summary>
    internal static int TicksOf(float seconds) => (int)SimMath.Round(seconds * TickRate.TicksPerSecond);

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _sworn);
        walker.Walk(ref _last);
        walker.Walk(ref _lastKept);
        walker.Walk(ref _ticksLeft);
        walker.Walk(ref _count);
        walker.Walk(ref _heldTicks);
        walker.Walk(ref _lostUnit);
        walker.Walk(ref _restTicks);
        walker.Walk(ref _weakTicks);
        int offers = _offers.Count;
        walker.Walk(ref offers);
        if (walker.IsReading)
        {
            _offers.Clear();
        }

        for (int i = 0; i < offers; i++)
        {
            DefinitionId oath = walker.IsReading ? default : _offers[i];
            walker.Walk(ref oath);
            if (walker.IsReading)
            {
                _offers.Add(oath);
            }
        }
    }
}
