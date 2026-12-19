using System;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>Outcome of validating a building placement position, including the rejection and its user-facing message.</summary>
public readonly struct PlacementValidationResult
{
    public readonly bool IsValid;
    public readonly PlacementRejection Reason;
    public readonly string Message;
    public readonly Vector3 PlacementPosition;

    public PlacementValidationResult(bool isValid, PlacementRejection reason, string message, Vector3 placementPosition)
    {
        IsValid = isValid;
        Reason = reason;
        Message = message;
        PlacementPosition = placementPosition;
    }
}

/// <summary>
/// Building placement for the human player and the Bot: a thin wrapper over the simulation's
/// placement check (side-effect free, for the preview every frame) and its place-building order,
/// with the UI text of each rejection.
/// </summary>
public static class BuildingPlacementService
{
    public static PlacementValidationResult ValidatePlacement(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        MatchController? match = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(null);
        Vector3 flat = new(worldPosition.X, 0f, worldPosition.Z);
        if (controller == null || controller.Config == null)
        {
            return new PlacementValidationResult(false, PlacementRejection.UnbuildableGround, "Match not initialized", flat);
        }

        if (!controller.IsInitialized)
        {
            controller.InitializeMatch();
        }

        PlacementCheck check;
        if (controller.Simulation is Simulation.Matches.Match simulation)
        {
            check = simulation.CheckPlacement(side, DefinitionIds.Of(type), flat.ToNumerics());
        }
        else if (controller.LastView is MatchView view)
        {
            // A LAN Guest runs no match: it previews from what its view knows, and the Host answers the order.
            check = PlacementPreview.Check(view, controller.Definitions!, controller.StartSettings(), side, DefinitionIds.Of(type), flat.ToNumerics());
        }
        else
        {
            return new PlacementValidationResult(false, PlacementRejection.InFogOfWar, "Waiting for the Host", flat);
        }

        PlacementRejection rejection = controller.HasMatchEnded && Array.IndexOf(BuildingCatalog.BuildableTypes, type) >= 0
            ? PlacementRejection.MatchEnded
            : check.Rejection;
        return Result(controller, side, type, rejection, check.Position.ToGodot());
    }

    /// <summary>
    /// Checks and queues <paramref name="side"/>'s order to place <paramref name="type"/> near
    /// <paramref name="worldPosition"/>: true when the match's placement check passes now. The site
    /// appears when the order applies on the next tick; a refusal then is reported through the match.
    /// </summary>
    public static bool TryPlaceBuilding(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        out PlacementValidationResult validation,
        MatchController? match = null) =>
        TryPlaceBuilding(side, side, type, worldPosition, out validation, match);

    /// <summary>Checks and queues a place-building order from <paramref name="issuer"/> (a LAN Guest's Side, as the Host authenticated it).</summary>
    public static bool TryPlaceBuilding(
        SideId issuer,
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        out PlacementValidationResult validation,
        MatchController? match = null,
        Action<OrderOutcome>? answered = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(null);
        Vector3 flat = new(worldPosition.X, 0f, worldPosition.Z);
        if (controller == null || controller.Config == null)
        {
            validation = new PlacementValidationResult(false, PlacementRejection.UnbuildableGround, "Match not initialized", flat);
            return false;
        }

        validation = ValidatePlacement(side, type, worldPosition, controller);
        if (!validation.IsValid)
        {
            return false;
        }

        controller.Submit(issuer, MatchOrders.PlaceBuilding(side, type, worldPosition), answered ?? (outcome =>
            controller.ReportRefusal(OrderRejectionText.Format(outcome))));
        return true;
    }

    /// <summary>
    /// The placement result <paramref name="outcome"/> of <paramref name="side"/>'s order to place
    /// <paramref name="type"/> at <paramref name="position"/> stands for, worded for the placement UI.
    /// </summary>
    public static PlacementValidationResult ResultOf(
        MatchController controller, SideId side, BuildingType type, OrderOutcome outcome, Vector3 position)
    {
        ArgumentNullException.ThrowIfNull(controller);
        if (outcome.Succeeded)
        {
            return new PlacementValidationResult(true, PlacementRejection.None, string.Empty, position);
        }

        PlacementRejection rejection = OrderRejections.ToPlacement(outcome.Rejection);
        if (rejection == PlacementRejection.None || controller.Config == null)
        {
            // Not a placement reason (the Side was Defeated, say): the order's own wording.
            return new PlacementValidationResult(false, PlacementRejection.UnbuildableGround, OrderRejectionText.Format(outcome), position);
        }

        return Result(controller, side, type, rejection, position);
    }

    /// <summary>
    /// True when <paramref name="side"/> already has as many of <paramref name="type"/> (Construction
    /// sites included) as a Side may have, e.g. two HQs; <paramref name="message"/> says so.
    /// </summary>
    public static bool IsAtBuildingLimit(MatchController match, SideId side, BuildingType type, out string message)
    {
        message = string.Empty;
        int limit = BuildingCatalog.GetMaxPerSide(type);
        if (limit <= 0 || !match.IsInitialized)
        {
            return false;
        }

        int count = 0;
        foreach (Building building in match.GetBuildings(side))
        {
            if (building.Type == type && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                count++;
            }
        }

        if (count < limit)
        {
            return false;
        }

        message = PlacementRejectionText.LimitReached(type);
        return true;
    }

    private static PlacementValidationResult Result(MatchController controller, SideId side, BuildingType type, PlacementRejection rejection, Vector3 position)
    {
        if (rejection == PlacementRejection.None)
        {
            return new PlacementValidationResult(true, rejection, string.Empty, position);
        }

        GoodsContext at = GoodsContexts.At(position);
        string message = PlacementRejectionText.Format(
            rejection, type, controller.Config!.GetBuildingCost(type), controller.GoodsAt(side, at));
        return new PlacementValidationResult(false, rejection, message, position);
    }
}

/// <summary>The UI text of each <see cref="PlacementRejection"/>: the cursor message, the Bot's notes and LAN Guest feedback.</summary>
public static class PlacementRejectionText
{
    public static string Format(PlacementRejection rejection, BuildingType type, GoodAmounts cost, GoodAmounts available) => rejection switch
    {
        PlacementRejection.None => string.Empty,
        PlacementRejection.InvalidBuildingType => $"Cannot build {BuildingCatalog.GetDisplayName(type)}",
        PlacementRejection.MatchEnded => "Match has ended",
        PlacementRejection.BuildingLimitReached => LimitReached(type),
        PlacementRejection.OutOfBounds => "Outside playable bounds",
        PlacementRejection.NearRamp => "Too close to a Ramp",
        PlacementRejection.InFogOfWar => "In fog of war",
        PlacementRejection.BlockedByRobot => "Blocked by Robot",
        PlacementRejection.BlockedByBuilding => "Blocked by building",
        PlacementRejection.BlockedByDeposit => "Blocked by Deposit",
        PlacementRejection.BlockedByObstacle => "Blocked by terrain",
        PlacementRejection.UnbuildableGround => "Unbuildable ground",
        PlacementRejection.InsufficientResources => Shortage(cost, available),
        _ => "Can't build here",
    };

    public static string LimitReached(BuildingType type) =>
        $"{BuildingCatalog.GetDisplayName(type)} limit reached ({BuildingCatalog.GetMaxPerSide(type)})";

    private static string Shortage(GoodAmounts cost, GoodAmounts available)
    {
        // The missing amounts: "Need 12 more Ore", "Need 5 more Wood and 12 more Ore".
        string missing = GoodCatalog.FormatMissing(cost, available, "more ");
        return string.IsNullOrEmpty(missing) ? "Not enough goods" : $"Need {missing}";
    }
}
