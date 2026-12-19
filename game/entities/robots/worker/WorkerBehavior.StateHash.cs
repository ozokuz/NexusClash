using NexusClash.Match;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>The Worker's order state as the match state hash sees it.</summary>
public sealed partial class WorkerBehavior
{
    /// <summary>Adds the Worker's order, targets, cargo and timers to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add((int)state);
        hasher.Add(assignedStation);
        hasher.Add(stationAfterUnload);
        hasher.Add(assignedConstructionSite);
        hasher.Add(targetDeposit?.NetId ?? 0);
        hasher.Add(attackTarget);
        hasher.Add((int)cargoType);
        hasher.Add(cargoAmount);
        hasher.Add(oneTimeDelivery);
        hasher.Add(gatherUnitTimer);
        hasher.Add(unloadTimer);
        hasher.Add(meleeCooldown);
        hasher.Add(repathCooldown);
    }
}
