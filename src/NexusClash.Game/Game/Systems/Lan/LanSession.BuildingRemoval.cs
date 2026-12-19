using System;
using NexusClash.Match;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

public sealed partial class LanSession
{
    /// <summary>Raised on the Host when a Guest gives a Deconstruct, cancel-Deconstruct or Demolish Order.</summary>
    public event Action<ulong, PacketReader>? BuildingRemovalReceived;

    private void HandleBuildingRemovalMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            BuildingRemovalReceived?.Invoke(senderClientId, reader);
        }
    }
}
