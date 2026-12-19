using NexusClash.Match;

namespace NexusClash.Entities.Robots.Worker;

/// <summary>The Worker's order state as the match state hash sees it.</summary>
public sealed partial class WorkerBehavior
{
    /// <summary>Adds the Worker's order, targets, cargo and timers to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add((int)_state);
        hasher.Add(_assignedStation);
        hasher.Add(_stationAfterUnload);
        hasher.Add(_assignedConstructionSite);
        hasher.Add(_targetDeposit?.NetId ?? 0);
        hasher.Add(_attackTarget);
        hasher.Add((int)_cargoType);
        hasher.Add(_cargoAmount);
        hasher.Add(_oneTimeDelivery);
        hasher.Add(_gatherUnitTimer);
        hasher.Add(_unloadTimer);
        hasher.Add(_meleeCooldown);
        hasher.Add(_repathCooldown);
    }
}
