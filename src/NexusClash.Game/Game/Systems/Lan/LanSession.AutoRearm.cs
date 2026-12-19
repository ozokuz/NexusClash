using System;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>Routes a Guest's Auto-rearm toggle Order to the Host.</summary>
public sealed partial class LanSession
{
    public event Action<ulong, PacketReader>? SetAutoRearmReceived;

    private void HandleSetAutoRearmMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            SetAutoRearmReceived?.Invoke(senderClientId, reader);
        }
    }
}
