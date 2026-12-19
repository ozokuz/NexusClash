using System;

namespace NexusClash.Systems.Lan;

/// <summary>Routes a Guest's queued Orders to the Host's match.</summary>
public sealed partial class LanSession
{
    public event Action<ulong, LanPacketReader>? QueuedOrderReceived;

    private void HandleQueuedOrderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            QueuedOrderReceived?.Invoke(senderClientId, reader);
        }
    }
}
