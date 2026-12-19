using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>The Attack-move Order from a Guest: sent to the Host, validated and applied there.</summary>
public sealed partial class LanMatchSync
{
    public void SendAttackMoveOrderToHost(IReadOnlyList<Robot> robots, Vector3 targetPoint)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using PacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteMoveOrder(writer, _sendRobotIdBuffer, targetPoint);
        _session.SendMessageToHost(LanMessages.CmdAttackMoveOrder, writer);
    }

    private void HandleAttackMoveOrderReceived(ulong senderClientId, PacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadMoveOrder(reader, _receivedRobotIds, out Vector3 targetPoint);
        ExecuteValidatedAttackMoveOrderForSide(side, _receivedRobotIds, targetPoint, sendFeedbackToGuest: true);
    }

    public MoveOrderResult ExecuteValidatedAttackMoveOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, Vector3 targetPoint, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteAttackMoveOrder(_match!, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);
}
