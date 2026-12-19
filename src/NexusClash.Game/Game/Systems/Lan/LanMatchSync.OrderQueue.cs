using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>A Guest's queued Orders travel to the Host, which validates and queues them (ADR 0001).</summary>
public sealed partial class LanMatchSync
{
    public void SendQueuedOrderToHost(IReadOnlyList<Robot> robots, MatchOrderKind kind, SideEntity? target, Vector3 point)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        int targetNetId = target != null && GodotObject.IsInstanceValid(target) && target.NetId > 0 ? target.NetId : 0;
        using LanPacketWriter writer = new(48 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteQueuedOrder(writer, kind, sendRobotIdBuffer, targetNetId, point);
        session.SendMessageToHost(LanMessages.CmdQueuedOrder, writer);
    }

    private void HandleQueuedOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadQueuedOrder(reader, out MatchOrderKind kind, receivedRobotIds, out int targetNetId, out Vector3 point);
        ExecuteValidatedQueuedOrderForSide(side, kind, receivedRobotIds, targetNetId, point, sendFeedbackToGuest: true);
    }

    public QueueOrderResult ExecuteValidatedQueuedOrderForSide(
        SideId senderSide, MatchOrderKind kind, IReadOnlyList<int> robotNetIds, int targetNetId, Vector3 point, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteQueuedOrder(match!, senderSide, kind, robotNetIds, targetNetId, point, sendFeedbackToGuest);
}
