using System.Collections.Generic;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>The Auto-rearm toggle Order from a Guest: sent to the Host, validated and applied there.</summary>
public sealed partial class LanMatchSync
{
    public void SendSetAutoRearmToHost(IReadOnlyList<Robot> robots, bool enabled)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using PacketWriter writer = new(16 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteSetAutoRearm(writer, _sendRobotIdBuffer, enabled);
        _session.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
    }

    private void HandleSetAutoRearmReceived(ulong senderClientId, PacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadSetAutoRearm(reader, _receivedRobotIds, out bool enabled);
        ExecuteValidatedSetAutoRearmForSide(side, _receivedRobotIds, enabled, sendFeedbackToGuest: true);
    }

    public AutoRearmOrderResult ExecuteValidatedSetAutoRearmForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, bool enabled, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteSetAutoRearm(_match!, senderSide, robotNetIds, enabled, sendFeedbackToGuest);
}
