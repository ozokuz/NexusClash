using System.Collections.Generic;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>The Auto-rearm toggle Order from a Guest: sent to the Host, validated and applied there.</summary>
public sealed partial class LanMatchSync
{
    public void SendSetAutoRearmToHost(IReadOnlyList<Robot> robots, bool enabled)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(16 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteSetAutoRearm(writer, sendRobotIdBuffer, enabled);
        session.SendMessageToHost(LanMessages.CmdSetAutoRearm, writer);
    }

    private void HandleSetAutoRearmReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadSetAutoRearm(reader, receivedRobotIds, out bool enabled);
        ExecuteValidatedSetAutoRearmForSide(side, receivedRobotIds, enabled, sendFeedbackToGuest: true);
    }

    public AutoRearmOrderResult ExecuteValidatedSetAutoRearmForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, bool enabled, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteSetAutoRearm(match!, senderSide, robotNetIds, enabled, sendFeedbackToGuest);
}
