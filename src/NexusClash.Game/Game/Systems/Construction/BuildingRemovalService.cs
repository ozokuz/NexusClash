using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The Deconstruct, cancel-Deconstruct and Demolish Orders on a Side's own buildings and
/// Construction sites, shared by players, Bots, the LAN Host and Replays. Each records its Order
/// before checking it, so a refused Order replays the same way.
/// </summary>
public static class BuildingRemovalService
{
    public const string HqNeedsAnotherHqReason = "An HQ can be Deconstructed only while you have another finished HQ";
    public const string CannotDemolishHqReason = "An HQ can't be Demolished";
    public const string NotDeconstructingReason = "Not being Deconstructed";
    public const string AlreadyDeconstructingReason = "Already being Deconstructed";
    public const string BuildingGoneReason = "That building is gone";

    /// <summary>Orders <paramref name="building"/> taken apart; false with a reason when refused.</summary>
    public static bool TryDeconstruct(Building? building, MatchController? match, out string failureReason)
    {
        MatchController? controller = Resolve(building, match);
        RecordOrder(controller, MatchOrderKind.Deconstruct, building);
        if (!CanDeconstruct(building, controller, out failureReason) || controller == null)
        {
            return false;
        }

        building!.BeginDeconstruct(controller);
        return true;
    }

    /// <summary>Stops a running Deconstruct at no cost.</summary>
    public static bool TryCancelDeconstruct(Building? building, MatchController? match, out string failureReason)
    {
        MatchController? controller = Resolve(building, match);
        RecordOrder(controller, MatchOrderKind.CancelDeconstruct, building);
        if (!IsPresent(building))
        {
            failureReason = BuildingGoneReason;
            return false;
        }

        if (!building!.IsDeconstructing)
        {
            failureReason = NotDeconstructingReason;
            return false;
        }

        building.CancelDeconstruct();
        failureReason = string.Empty;
        return true;
    }

    /// <summary>Destroys <paramref name="building"/> at once with nothing back; false with a reason when refused.</summary>
    public static bool TryDemolish(Building? building, MatchController? match, out string failureReason)
    {
        MatchController? controller = Resolve(building, match);
        RecordOrder(controller, MatchOrderKind.Demolish, building);
        if (!CanDemolish(building, out failureReason))
        {
            return false;
        }

        building!.DestroyBuilding();
        return true;
    }

    /// <summary>Gives the removal Order <paramref name="action"/> on <paramref name="building"/>.</summary>
    public static bool TryApply(BuildingRemovalAction action, Building? building, MatchController? match, out string failureReason) =>
        action switch
        {
            BuildingRemovalAction.Deconstruct => TryDeconstruct(building, match, out failureReason),
            BuildingRemovalAction.CancelDeconstruct => TryCancelDeconstruct(building, match, out failureReason),
            BuildingRemovalAction.Demolish => TryDemolish(building, match, out failureReason),
            _ => Refuse("Unknown Order", out failureReason),
        };

    /// <summary>Whether a Deconstruct of <paramref name="building"/> may start now, and why not.</summary>
    public static bool CanDeconstruct(Building? building, MatchController? match, out string failureReason)
    {
        if (!IsPresent(building))
        {
            failureReason = BuildingGoneReason;
            return false;
        }

        if (building!.IsDeconstructing)
        {
            failureReason = AlreadyDeconstructingReason;
            return false;
        }

        if (building.IsUnderAttack)
        {
            failureReason = UnderAttackReason(building);
            return false;
        }

        if (building.Type == BuildingType.HQ && (match == null || !match.HasAnotherStandingHq(building)))
        {
            failureReason = HqNeedsAnotherHqReason;
            return false;
        }

        failureReason = string.Empty;
        return true;
    }

    /// <summary>
    /// Whether <paramref name="building"/> may be Demolished now, and why not. With
    /// <paramref name="allowNetworkProxy"/> a LAN Guest's view of its own building is checked too,
    /// so its UI can ask to confirm before sending the Order to the Host.
    /// </summary>
    public static bool CanDemolish(Building? building, out string failureReason, bool allowNetworkProxy = false)
    {
        if (!IsPresent(building, allowNetworkProxy))
        {
            failureReason = BuildingGoneReason;
            return false;
        }

        if (building!.Type == BuildingType.HQ)
        {
            failureReason = CannotDemolishHqReason;
            return false;
        }

        if (building.IsUnderAttack)
        {
            failureReason = UnderAttackReason(building);
            return false;
        }

        failureReason = string.Empty;
        return true;
    }

    /// <summary>The refusal for a building still inside its under-attack window, with whole seconds left.</summary>
    public static string UnderAttackReason(Building building) =>
        $"Under attack: wait {Mathf.CeilToInt(building.UnderAttackSecondsRemaining)} s";

    private static bool Refuse(string reason, out string failureReason)
    {
        failureReason = reason;
        return false;
    }

    private static bool IsPresent(Building? building, bool allowNetworkProxy = false) =>
        building != null && GodotObject.IsInstanceValid(building) && building.IsAlive
        && (allowNetworkProxy || !building.IsNetworkProxy);

    private static MatchController? Resolve(Building? building, MatchController? match) =>
        match ?? (building != null && GodotObject.IsInstanceValid(building) ? MatchController.FindFor(building) : null);

    private static void RecordOrder(MatchController? controller, MatchOrderKind kind, Building? building)
    {
        if (controller != null && building != null && GodotObject.IsInstanceValid(building))
        {
            controller.RecordOrder(MatchOrder.ForBuilding(kind, building, 0));
        }
    }
}
