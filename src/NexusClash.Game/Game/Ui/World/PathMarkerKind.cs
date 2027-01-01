using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Ui.World;

/// <summary>What a Path marker stands for, which sets its color.</summary>
public enum PathMarkerKind
{
    Move,
    AttackMove,
    Attack,
    Work,
    Rearm,
}

/// <summary>Maps Order kinds onto <see cref="PathMarkerKind"/>s: adding an Order kind is one line here.</summary>
public static class PathMarkerKinds
{
    public static PathMarkerKind ForOrder(MatchOrderKind kind) => kind switch
    {
        MatchOrderKind.AttackMove => PathMarkerKind.AttackMove,
        MatchOrderKind.Attack => PathMarkerKind.Attack,
        MatchOrderKind.AssignWorker or MatchOrderKind.Build or MatchOrderKind.DeliverCargo or MatchOrderKind.Retrain
            or MatchOrderKind.Crew or MatchOrderKind.Clear or MatchOrderKind.TakeApart or MatchOrderKind.GatherPile or MatchOrderKind.Steal or MatchOrderKind.SetStake or MatchOrderKind.PullStake or MatchOrderKind.JoinRace or MatchOrderKind.Carry or MatchOrderKind.WorkOnRoads or MatchOrderKind.StartGenerator or MatchOrderKind.EmptyCatcher or MatchOrderKind.TakePost
            or MatchOrderKind.GiveCharge or MatchOrderKind.PushAside or MatchOrderKind.CarryOff or MatchOrderKind.DeliverToEvent or MatchOrderKind.AttendEvent or MatchOrderKind.SendEnvoy or MatchOrderKind.FetchFromEvent or MatchOrderKind.FetchWounded => PathMarkerKind.Work,
        MatchOrderKind.Rearm or MatchOrderKind.GoCharge => PathMarkerKind.Rearm,
        _ => PathMarkerKind.Move,
    };
}

/// <summary>One Path marker: where an Order leads and what kind of Order it is.</summary>
public readonly record struct PathMarker(Vector3 Position, PathMarkerKind Kind);
