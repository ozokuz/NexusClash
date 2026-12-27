using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Peoples;

/// <summary>A people that moves into the town that invites it, and plays there once in each cycle (<see cref="Wishes.FillHouse"/>).</summary>
/// <param name="home">Where it lives while nobody has it.</param>
internal sealed class Stage(Vector3 home)
{
    private Vector3 _home = home;
    private int _host = (int)SideId.Neutral;
    private int _since;
    private int _last = (int)SideId.Neutral;
    private int _crowd;
    private int _watched;
    private bool _isShow;
    private bool _wasFull;

    public Vector3 Home => _home;

    /// <summary>In whose town it is; null while it is at <see cref="Home"/>.</summary>
    public SideId? Host => _host == (int)SideId.Neutral ? null : (SideId)_host;

    /// <summary>The Weather cycle in which it moved in.</summary>
    public int Since => _since;

    /// <summary>Whose town it left when the last cycle ended, which has to let others invite it first; null for nobody's.</summary>
    public SideId? Last => _last == (int)SideId.Neutral ? null : (SideId)_last;

    /// <summary>How many Workers of the host stand and watch.</summary>
    public int Crowd { get => _crowd; set => _crowd = value; }

    /// <summary>For how many seconds of this cycle the crowd was large enough.</summary>
    public int Watched { get => _watched; set => _watched = value; }

    /// <summary>True while it plays.</summary>
    public bool IsShow { get => _isShow; set => _isShow = value; }

    /// <summary>True in the cycle after one with a whole show in the town where it is.</summary>
    public bool WasFull => _wasFull;

    public void MoveIn(SideId host, int cycle)
    {
        (_host, _since, _last) = ((int)host, cycle, (int)SideId.Neutral);
        BeginCycle(wasFull: false);
    }

    /// <summary>It is back home. <paramref name="last"/> is whom it left as a friend; null when that Side is out or it is angry at it, which is worse.</summary>
    public void MoveOut(SideId? last)
    {
        (_host, _since, _last) = ((int)SideId.Neutral, 0, (int)(last ?? SideId.Neutral));
        BeginCycle(wasFull: false);
    }

    public void BeginCycle(bool wasFull) => (_crowd, _watched, _isShow, _wasFull) = (0, 0, false, wasFull);

    /// <summary>A cycle went by without anybody inviting it: now whoever had it last may.</summary>
    public void ForgetLast() => _last = (int)SideId.Neutral;

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _home);
        walker.Walk(ref _host);
        walker.Walk(ref _since);
        walker.Walk(ref _last);
        walker.Walk(ref _crowd);
        walker.Walk(ref _watched);
        walker.Walk(ref _isShow);
        walker.Walk(ref _wasFull);
    }
}
