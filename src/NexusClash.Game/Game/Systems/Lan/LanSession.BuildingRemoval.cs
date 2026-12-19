using System;
using NexusClash.Match;

namespace NexusClash.Systems.Lan;

public sealed partial class LanSession
{
    /// <summary>Raised on the Host when a Guest gives a Deconstruct, cancel-Deconstruct or Demolish Order.</summary>
    public event Action<ulong, LanPacketReader>? BuildingRemovalReceived;

    private void HandleBuildingRemovalMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            BuildingRemovalReceived?.Invoke(senderClientId, reader);
        }
    }
}
