using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's Attack-move Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public MoveOrderResult ExecuteAttackMoveOrder(
        MatchController match,
        SideId senderSide,
        IReadOnlyList<int> robotNetIds,
        Vector3 targetPoint,
        bool sendFeedbackToGuest) =>
        ExecuteGroupMove(MatchOrderKind.AttackMove, match, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);
}
