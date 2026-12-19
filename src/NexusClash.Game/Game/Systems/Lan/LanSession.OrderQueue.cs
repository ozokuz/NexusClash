using System;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>Routes a Guest's queued Orders to the Host's match.</summary>
public sealed partial class LanSession
{
    public event Action<ulong, PacketReader>? QueuedOrderReceived;

    private void HandleQueuedOrderMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            QueuedOrderReceived?.Invoke(senderClientId, reader);
        }
    }
}
