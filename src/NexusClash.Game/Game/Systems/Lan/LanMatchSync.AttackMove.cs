using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>The Attack-move Order from a Guest: sent to the Host, validated and applied there.</summary>
public sealed partial class LanMatchSync
{
    public void SendAttackMoveOrderToHost(IReadOnlyList<Robot> robots, Vector3 targetPoint)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteMoveOrder(writer, sendRobotIdBuffer, targetPoint);
        session.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
    }

    private void HandleAttackMoveOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadMoveOrder(reader, receivedRobotIds, out Vector3 targetPoint);
        ExecuteValidatedAttackMoveOrderForSide(side, receivedRobotIds, targetPoint, sendFeedbackToGuest: true);
    }

    public MoveOrderResult ExecuteValidatedAttackMoveOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, Vector3 targetPoint, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteAttackMoveOrder(match!, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);
}
