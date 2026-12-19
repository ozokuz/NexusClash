using Godot;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

public sealed partial class HumanPlayerInput
{
    /// <summary>
    /// Raised when the player gives the selected Robots an Order, with its kind and where it leads.
    /// Local UI only (the order ping of the Path markers): fires on a LAN Guest too.
    /// </summary>
    public event System.Action<MatchOrderKind, Vector3>? OrderPinged;

    private void PingOrder(MatchOrderKind kind, SideEntity? target, Vector3 point)
    {
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target) && target.IsInsideTree();
        OrderPinged?.Invoke(kind, hasTarget ? target!.GlobalPosition : point);
    }
}
