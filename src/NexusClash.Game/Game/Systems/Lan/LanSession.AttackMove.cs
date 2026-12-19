using System;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>Routes a Guest's Attack-move Order to the Host.</summary>
public sealed partial class LanSession
{
    public event Action<ulong, PacketReader>? AttackMoveOrderReceived;

    private void HandleAttackMoveOrderMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            AttackMoveOrderReceived?.Invoke(senderClientId, reader);
        }
    }
}
