using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Robots.Worker;

public sealed partial class WorkerBehavior
{
    /// <summary>A Worker's orders and cargo in a keyframe (ADR 0009); entities it works with go by NetId.</summary>
    internal sealed record Keyframe(
        WorkerState State,
        KeyframeRef AssignedStation,
        KeyframeRef StationAfterUnload,
        KeyframeRef AssignedConstructionSite,
        KeyframeRef TargetDeposit,
        KeyframeRef AttackTarget,
        RawResourceType CargoType,
        int CargoAmount,
        bool OneTimeDelivery,
        float GatherUnitTimer,
        float UnloadTimer,
        float MeleeCooldown,
        float RepathCooldown);

    internal Keyframe CaptureKeyframe(MatchController match) => new(
        _state,
        match.RefOf(_assignedStation),
        match.RefOf(_stationAfterUnload),
        match.RefOf(_assignedConstructionSite),
        match.RefOf(_targetDeposit),
        match.RefOf(_attackTarget),
        _cargoType,
        _cargoAmount,
        _oneTimeDelivery,
        _gatherUnitTimer,
        _unloadTimer,
        _meleeCooldown,
        _repathCooldown);

    /// <summary>Puts the Worker back to <paramref name="keyframe"/>; the entities it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        _assignedStation = null;
        _assignedConstructionSite = null;
        SetAssignedStation(match.Resolve<Building>(keyframe.AssignedStation));
        SetAssignedConstructionSite(match.Resolve<Building>(keyframe.AssignedConstructionSite));
        _stationAfterUnload = match.Resolve<Building>(keyframe.StationAfterUnload);
        _targetDeposit = match.Resolve<Deposit>(keyframe.TargetDeposit);
        _attackTarget = match.Resolve<SideEntity>(keyframe.AttackTarget);
        _state = keyframe.State;
        _cargoType = keyframe.CargoType;
        _cargoAmount = keyframe.CargoAmount;
        _oneTimeDelivery = keyframe.OneTimeDelivery;
        _gatherUnitTimer = keyframe.GatherUnitTimer;
        _unloadTimer = keyframe.UnloadTimer;
        _meleeCooldown = keyframe.MeleeCooldown;
        _repathCooldown = keyframe.RepathCooldown;
    }

    /// <summary>Lets go of the station and Construction site, before the Robot is restored or removed.</summary>
    internal void ReleaseAssignmentsForKeyframe()
    {
        UnsubscribeFromStation();
        _assignedStation = null;
        ClearConstructionAssignment();
    }
}
