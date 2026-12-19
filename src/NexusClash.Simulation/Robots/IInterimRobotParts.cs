using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Robots;

/// <summary>
/// The parts of a Robot that still run on the game's nodes until combat moves in (#17): Combat
/// robot targeting, firing and rearming, and damage dealt through the nodes so their hit and
/// death events play. The game's match controller implements it; a match without one has no
/// Combat robot behaviour and applies damage itself.
/// </summary>
public interface IInterimRobotParts
{
    /// <summary>Runs Combat robot <paramref name="robot"/>'s combat for this tick, in its slot of the Side phase.</summary>
    void TickCombat(EntityId robot);

    /// <summary>True while Robot <paramref name="robot"/> carries out a combat Order (moving, attacking, rearming).</summary>
    bool HasCombatOrder(EntityId robot);

    /// <summary>True while it has a combat Order or fires at whatever comes in range: it does not recover at an HQ.</summary>
    bool IsCombatBusy(EntityId robot);

    /// <summary>Drops Robot <paramref name="robot"/>'s combat Orders: a Move replaces them.</summary>
    void CancelCombatOrders(EntityId robot);

    /// <summary>Starts a queued combat Order (Attack-move, a Combat robot's Attack, Rearm); false when it no longer applies.</summary>
    bool StartCombatOrder(EntityId robot, QueuedOrder order);

    /// <summary>Deals <paramref name="amount"/> damage to Robot or building <paramref name="target"/> through its node.</summary>
    void DealDamage(EntityId target, int amount);
}
