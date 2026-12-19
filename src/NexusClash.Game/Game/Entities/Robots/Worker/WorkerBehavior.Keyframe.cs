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
        state,
        match.RefOf(assignedStation),
        match.RefOf(stationAfterUnload),
        match.RefOf(assignedConstructionSite),
        match.RefOf(targetDeposit),
        match.RefOf(attackTarget),
        cargoType,
        cargoAmount,
        oneTimeDelivery,
        gatherUnitTimer,
        unloadTimer,
        meleeCooldown,
        repathCooldown);

    /// <summary>Puts the Worker back to <paramref name="keyframe"/>; the entities it names must be restored already.</summary>
    internal void RestoreKeyframe(Keyframe keyframe, MatchController match)
    {
        assignedStation = null;
        assignedConstructionSite = null;
        SetAssignedStation(match.Resolve<Building>(keyframe.AssignedStation));
        SetAssignedConstructionSite(match.Resolve<Building>(keyframe.AssignedConstructionSite));
        stationAfterUnload = match.Resolve<Building>(keyframe.StationAfterUnload);
        targetDeposit = match.Resolve<Deposit>(keyframe.TargetDeposit);
        attackTarget = match.Resolve<SideEntity>(keyframe.AttackTarget);
        state = keyframe.State;
        cargoType = keyframe.CargoType;
        cargoAmount = keyframe.CargoAmount;
        oneTimeDelivery = keyframe.OneTimeDelivery;
        gatherUnitTimer = keyframe.GatherUnitTimer;
        unloadTimer = keyframe.UnloadTimer;
        meleeCooldown = keyframe.MeleeCooldown;
        repathCooldown = keyframe.RepathCooldown;
    }

    /// <summary>Lets go of the station and Construction site, before the Robot is restored or removed.</summary>
    internal void ReleaseAssignmentsForKeyframe()
    {
        UnsubscribeFromStation();
        assignedStation = null;
        ClearConstructionAssignment();
    }
}
