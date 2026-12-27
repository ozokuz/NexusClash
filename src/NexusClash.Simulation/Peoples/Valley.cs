using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Peoples;

/// <summary>What a people that wants quiet knows of the fights near it (<see cref="Wishes.KeepQuiet"/>), and where it stands between two armies (<see cref="Gifts.StandBetween"/>).</summary>
internal sealed class Valley
{
    private int _struckFirst = (int)SideId.Neutral;
    private bool _hasStood;
    private Vector3 _place;
    private long _comesAt;
    private long _leavesAt;

    /// <summary>Who attacked first in the first fight near them in this cycle; null while it is quiet.</summary>
    public SideId? StruckFirst
    {
        get => _struckFirst == (int)SideId.Neutral ? null : (SideId)_struckFirst;
        set => _struckFirst = (int)(value ?? SideId.Neutral);
    }

    /// <summary>True once they stood up for the flag that flies there.</summary>
    public bool HasStood { get => _hasStood; set => _hasStood = value; }

    /// <summary>Where they go or sit.</summary>
    public Vector3 Place => _place;

    /// <summary>The tick in which they sit down there, and in which they leave; 0 while they are at home.</summary>
    public long ComesAt => _comesAt;

    /// <summary>See <see cref="ComesAt"/>.</summary>
    public long LeavesAt => _leavesAt;

    public void Send(Vector3 place, long comesAt, long leavesAt) => (_place, _comesAt, _leavesAt, _hasStood) = (place, comesAt, leavesAt, true);

    public void ComeHome() => (_place, _comesAt, _leavesAt) = (default, 0, 0);

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _struckFirst);
        walker.Walk(ref _hasStood);
        walker.Walk(ref _place);
        walker.Walk(ref _comesAt);
        walker.Walk(ref _leavesAt);
    }
}
