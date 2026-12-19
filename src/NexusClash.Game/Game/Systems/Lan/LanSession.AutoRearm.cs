using System;

namespace NexusClash.Systems.Lan;

/// <summary>Routes a Guest's Auto-rearm toggle Order to the Host.</summary>
public sealed partial class LanSession
{
    public event Action<ulong, LanPacketReader>? SetAutoRearmReceived;

    private void HandleSetAutoRearmMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            SetAutoRearmReceived?.Invoke(senderClientId, reader);
        }
    }
}
