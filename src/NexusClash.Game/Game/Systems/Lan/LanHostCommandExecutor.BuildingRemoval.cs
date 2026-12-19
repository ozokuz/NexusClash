using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;

namespace NexusClash.Systems.Lan;

/// <summary>Executes a Guest's Deconstruct, cancel-Deconstruct or Demolish Order on the Host.</summary>
internal sealed partial class LanHostCommandExecutor
{
    public bool ExecuteBuildingRemoval(MatchController match, SideId senderSide, int buildingNetId, BuildingRemovalAction action, bool sendFeedbackToGuest)
    {
        MatchOrderKind kind = action switch
        {
            BuildingRemovalAction.Deconstruct => MatchOrderKind.Deconstruct,
            BuildingRemovalAction.CancelDeconstruct => MatchOrderKind.CancelDeconstruct,
            BuildingRemovalAction.Demolish => MatchOrderKind.Demolish,
            _ => (MatchOrderKind)0,
        };
        return SubmitForBuilding(kind, match, senderSide, buildingNetId, 0, sendFeedbackToGuest);
    }
}
