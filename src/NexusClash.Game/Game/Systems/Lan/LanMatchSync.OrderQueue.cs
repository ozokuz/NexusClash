using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>A Guest's queued Orders travel to the Host, which validates and queues them (ADR 0001).</summary>
public sealed partial class LanMatchSync
{
    public void SendQueuedOrderToHost(IReadOnlyList<Robot> robots, MatchOrderKind kind, SideEntity? target, Vector3 point)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        int targetNetId = target != null && GodotObject.IsInstanceValid(target) && !target.Id.IsNone ? target.Id.Value : 0;
        using PacketWriter writer = new(48 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteQueuedOrder(writer, kind, _sendRobotIdBuffer, targetNetId, point);
        _session.SendMessageToHost(LanMessages.CmdQueuedOrder, writer);
    }

    private void HandleQueuedOrderReceived(ulong senderClientId, PacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadQueuedOrder(reader, out MatchOrderKind kind, _receivedRobotIds, out int targetNetId, out Vector3 point);
        ExecuteValidatedQueuedOrderForSide(side, kind, _receivedRobotIds, targetNetId, point, sendFeedbackToGuest: true);
    }

    public QueueOrderResult ExecuteValidatedQueuedOrderForSide(
        SideId senderSide, MatchOrderKind kind, IReadOnlyList<int> robotNetIds, int targetNetId, Vector3 point, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteQueuedOrder(_match!, senderSide, kind, robotNetIds, targetNetId, point, sendFeedbackToGuest);
}
