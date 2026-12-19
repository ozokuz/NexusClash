using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;

namespace NexusClash.Systems.Lan;

internal sealed partial class LanHostCommandExecutor
{
    public bool ExecuteBuildingRemoval(MatchController match, SideId senderSide, int buildingNetId, BuildingRemovalAction action, bool sendFeedbackToGuest)
    {
        if (!match.TryGetBuildingByNetId(buildingNetId, out Building? building) || building == null || !building.IsAlive)
        {
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Cursor, BuildingRemovalService.BuildingGoneReason);
            }

            return false;
        }

        if (building.Side != senderSide)
        {
            if (sendFeedbackToGuest)
            {
                _sendFeedback(LanFeedbackChannel.Cursor, "Cannot control an enemy building");
            }

            return false;
        }

        if (!BuildingRemovalService.TryApply(action, building, match, out string reason))
        {
            if (sendFeedbackToGuest && !string.IsNullOrEmpty(reason))
            {
                _sendFeedback(LanFeedbackChannel.Cursor, reason);
            }

            return false;
        }

        if (sendFeedbackToGuest)
        {
            _sendSnapshot();
        }

        return true;
    }
}
