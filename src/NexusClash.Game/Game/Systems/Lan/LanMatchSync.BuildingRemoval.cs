using NexusClash.Entities.Buildings;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

public sealed partial class LanMatchSync
{
    /// <summary>On a Guest: sends a Deconstruct, cancel-Deconstruct or Demolish Order on <paramref name="building"/> to the Host.</summary>
    public void SendBuildingRemovalToHost(Building? building, BuildingRemovalAction action)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (building == null || building.Id.IsNone)
        {
            return;
        }

        using PacketWriter writer = new(16);
        LanMessages.WriteBuildingRemoval(writer, building.Id.Value, action);
        _session.SendMessageToHost(LanMessages.CmdBuildingRemoval, writer);
    }

    private void HandleBuildingRemovalReceived(ulong senderClientId, PacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadBuildingRemoval(reader, out int buildingNetId, out BuildingRemovalAction action);
        ExecuteValidatedBuildingRemovalForSide(side, buildingNetId, action, sendFeedbackToGuest: true);
    }

    /// <summary>On the Host: applies a Guest's removal Order if <paramref name="senderSide"/> owns the building.</summary>
    public bool ExecuteValidatedBuildingRemovalForSide(SideId senderSide, int buildingNetId, BuildingRemovalAction action, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteBuildingRemoval(_match!, senderSide, buildingNetId, action, sendFeedbackToGuest);
}
