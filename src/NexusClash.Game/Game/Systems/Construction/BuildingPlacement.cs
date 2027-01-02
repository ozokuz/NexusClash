using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>
/// Outcome of validating a building placement, including the rejection and its user-facing message,
/// the Build grid cells and quarter turn checked and the footprint centre they give.
/// </summary>
public readonly struct PlacementValidationResult
{
    public readonly bool IsValid;
    public readonly PlacementRejection Reason;

    /// <summary>Why it can't stand there; for a valid place what its player risks, or empty.</summary>
    public readonly string Message;
    public readonly Vector3 PlacementPosition;
    public readonly BuildPlacement Placement;
    private readonly IReadOnlyList<EntityId>? _unitsToMove;

    public PlacementValidationResult(
        bool isValid, PlacementRejection reason, string message, Vector3 placementPosition, BuildPlacement placement = default,
        IReadOnlyList<EntityId>? unitsToMove = null)
    {
        IsValid = isValid;
        Reason = reason;
        Message = message;
        PlacementPosition = placementPosition;
        Placement = placement;
        _unitsToMove = unitsToMove;
    }

    /// <summary>The Team's Idle Units that step off the footprint when the building is placed (#54): the preview's "will move" highlight.</summary>
    public IReadOnlyList<EntityId> UnitsToMove => _unitsToMove ?? [];
}

/// <summary>
/// Building placement for the human player and the Bot: a thin wrapper over the simulation's
/// placement check (side-effect free, for the preview every frame) and its place-building order,
/// with the UI text of each rejection. A world point picks the Build grid cells whose footprint
/// centre is nearest it (ADR 0014).
/// </summary>
public static class BuildingPlacementService
{
    /// <summary>
    /// Checks <paramref name="side"/>'s placement of <paramref name="type"/>, turned by
    /// <paramref name="rotation"/>, on the Build grid cells nearest <paramref name="worldPosition"/>, as a
    /// Construction site, as a stake for one, or for one of its buildings that moves there.
    /// </summary>
    public static PlacementValidationResult ValidatePlacement(
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        MatchController? match = null,
        BuildRotation rotation = BuildRotation.Deg0,
        PlacementPurpose purpose = PlacementPurpose.Site)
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
            check = purpose != PlacementPurpose.Site && controller.Definitions!.HasBuilding(type)
                ? simulation.CheckPlacement(side, type, simulation.BuildGrid.Near(controller.Definitions.GetBuilding(type), flat.ToNumerics(), rotation), purpose)
                : simulation.CheckPlacement(side, type, flat.ToNumerics(), rotation);
        }
        else if (controller.LastView is MatchView view)
        {
            // A LAN Guest runs no match: it previews from what its view knows, and the Host answers the order.
            check = PlacementPreview.Check(
                view, controller.Definitions!, controller.StartSettings(), side, type, flat.ToNumerics(), rotation, purpose, controller.SiteWays);
            // Whether the Units that step off have room needs the Host's navmesh: a refusal in its answer,
            // once in, decides. Whether the Side can afford it stays the view's: the answer may be older.
            if (purpose == PlacementPurpose.Site && check.UnitsToMove.Count > 0 && controller.LanSync is LanMatchSync sync
                && sync.TryGetHostPlacement(new PlacementQuery(type, check.Placement), view.Tick, out PlacementAnswer answer)
                && answer.Rejection is not (PlacementRejection.None or PlacementRejection.InsufficientResources))
            {
                check = check with { Rejection = answer.Rejection, UnitsToMove = answer.UnitsToMove };
            }
        }
        else
        {
            return new PlacementValidationResult(false, PlacementRejection.InFogOfWar, "Waiting for the Host", flat);
        }

        PlacementRejection rejection = controller.HasMatchEnded && controller.Config.Buildings.Find(type) is { Buildable: true }
            ? PlacementRejection.MatchEnded
            : check.Rejection;
        return Result(controller, side, type, rejection, check.Position.ToGodot(), check.Placement, check.UnitsToMove, check.IsInRing);
    }

    /// <summary>
    /// Whether Build grid cell (<paramref name="x"/>, <paramref name="z"/>) could take part of a
    /// <paramref name="type"/> of <paramref name="side"/>'s, as its match (or a LAN Guest's view) tells: the
    /// placement overlay's per-cell tint.
    /// </summary>
    public static PlacementRejection CheckCell(SideId side, DefinitionId type, int x, int z, MatchController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        if (controller.Simulation is Simulation.Matches.Match simulation)
        {
            return simulation.CheckCell(side, x, z, type);
        }

        return controller.LastView is MatchView view && controller.Definitions != null
            ? PlacementPreview.CheckCell(view, controller.Definitions, controller.StartSettings(), side, x, z, type, controller.SiteWays)
            : PlacementRejection.InFogOfWar;
    }

    /// <summary>
    /// Checks and queues <paramref name="side"/>'s order to place <paramref name="type"/>, turned by
    /// <paramref name="rotation"/>, on the Build grid cells nearest <paramref name="worldPosition"/>:
    /// true when the match's placement check passes now. The site appears when the order applies on
    /// the next tick; a refusal then is reported through the match.
    /// </summary>
    public static bool TryPlaceBuilding(
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        out PlacementValidationResult validation,
        MatchController? match = null,
        BuildRotation rotation = BuildRotation.Deg0,
        IReadOnlyList<EntityId>? workers = null) =>
        TryPlaceBuilding(side, side, type, worldPosition, out validation, match, rotation: rotation, workers: workers);

    /// <summary>Checks and queues a place-building order from <paramref name="issuer"/> (a LAN Guest's Side, as the Host authenticated it).</summary>
    public static bool TryPlaceBuilding(
        SideId issuer,
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        out PlacementValidationResult validation,
        MatchController? match = null,
        Action<OrderOutcome>? answered = null,
        BuildRotation rotation = BuildRotation.Deg0,
        IReadOnlyList<EntityId>? workers = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(null);
        Vector3 flat = new(worldPosition.X, 0f, worldPosition.Z);
        if (controller == null || controller.Config == null)
        {
            validation = new PlacementValidationResult(false, PlacementRejection.UnbuildableGround, "Match not initialized", flat);
            return false;
        }

        validation = ValidatePlacement(side, type, worldPosition, controller, rotation);
        if (!validation.IsValid)
        {
            return false;
        }

        controller.Submit(issuer, MatchOrders.PlaceBuilding(side, type, validation.Placement, workers), answered ?? (outcome =>
            controller.ReportRefusal(OrderRejectionText.Format(outcome))));
        return true;
    }

    /// <summary>
    /// The placement result <paramref name="outcome"/> of <paramref name="side"/>'s order to place
    /// <paramref name="type"/> at <paramref name="position"/> (the cells of <paramref name="placement"/>) stands for,
    /// worded for the placement UI.
    /// </summary>
    public static PlacementValidationResult ResultOf(
        MatchController controller, SideId side, DefinitionId type, OrderOutcome outcome, Vector3 position, BuildPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(controller);
        if (outcome.Succeeded)
        {
            return new PlacementValidationResult(true, PlacementRejection.None, string.Empty, position, placement);
        }

        PlacementRejection rejection = OrderRejections.ToPlacement(outcome.Rejection);
        if (rejection == PlacementRejection.None || controller.Config == null)
        {
            // Not a placement reason (the Side was Defeated, say): the order's own wording.
            return new PlacementValidationResult(false, PlacementRejection.UnbuildableGround, OrderRejectionText.Format(outcome), position, placement);
        }

        return Result(controller, side, type, rejection, position, placement);
    }

    /// <summary>
    /// True when <paramref name="side"/> can't have a <paramref name="type"/> for now wherever it stands: it is for a higher Tier, or the Side already has as many of <paramref name="type"/> (Construction
    /// sites included) as a Side may have, e.g. two HQs or one Hero building, or when its other Hero is alive; <paramref name="message"/> says so.
    /// </summary>
    public static bool IsAtBuildingLimit(MatchController match, SideId side, DefinitionId type, out string message)
    {
        message = match.LockTextOf(side, type) ?? string.Empty;
        if (message.Length > 0)
        {
            return true;
        }

        BuildingDefinition? wanted = match.Config.Buildings.Find(type);
        if (wanted is { IsHeroHome: true } && match.LastView?.SideOf(side)?.Hero?.Definition is DefinitionId alive && alive.Value != wanted.Hero)
        {
            message = PlacementRejectionText.AnotherHeroAlive;
            return true;
        }

        int limit = wanted is { IsHeroHome: true } ? 1 : wanted?.MaxPerSide ?? 0;
        if (limit <= 0 || !match.IsInitialized)
        {
            return false;
        }

        int count = 0;
        foreach (Building building in match.GetBuildings(side))
        {
            bool counts = building.Type == type || (wanted is { IsHeroHome: true } && building.Definition is { IsHeroHome: true });
            if (counts && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                count++;
            }
        }

        if (count < limit)
        {
            return false;
        }

        message = PlacementRejectionText.LimitReached(type, match.Config.Buildings);
        return true;
    }

    private static PlacementValidationResult Result(
        MatchController controller, SideId side, DefinitionId type, PlacementRejection rejection, Vector3 position, BuildPlacement placement,
        IReadOnlyList<EntityId>? unitsToMove = null, bool isInRing = false)
    {
        if (rejection == PlacementRejection.None)
        {
            return new PlacementValidationResult(true, rejection, isInRing ? PlacementRejectionText.InRing : string.Empty, position, placement, unitsToMove);
        }

        GoodsContext at = GoodsContexts.At(position);
        string message = (rejection is PlacementRejection.NeedsTier or PlacementRejection.NeedsTechnology ? controller.LockTextOf(side, type, place: position.ToNumerics()) : null) ?? PlacementRejectionText.Format(
            rejection, type, controller.Config!, controller.GoodsAt(side, at), controller.BillFor(side, type));
        return new PlacementValidationResult(false, rejection, message, position, placement, unitsToMove);
    }
}

/// <summary>The UI text of each <see cref="PlacementRejection"/>: the cursor message, the Bot's notes and LAN Guest feedback.</summary>
public static class PlacementRejectionText
{
    /// <summary>No refusal but a warning: the place is free, and something comes down on it.</summary>
    public const string InRing = "Something will fall here and flatten it: build at your own risk";

    public static string Format(PlacementRejection rejection, DefinitionId type, MatchConfig config, GoodAmounts available, GoodAmounts? bill = null) => rejection switch
    {
        PlacementRejection.None => string.Empty,
        PlacementRejection.InvalidBuildingType => $"Cannot build {config.Buildings.GetDisplayName(type)}",
        PlacementRejection.NotInFaction => $"Your Faction cannot build {config.Buildings.GetDisplayName(type)}",
        PlacementRejection.MatchEnded => "Match has ended",
        PlacementRejection.BuildingLimitReached => LimitReached(type, config.Buildings),
        PlacementRejection.OtherHeroAlive => AnotherHeroAlive,
        PlacementRejection.HeapsLieEmpty => $"{config.Buildings.Find(type)?.MaxEmpty ?? 0} of your heaps lie empty: use those first",
        PlacementRejection.InsufficientResources => Shortage(bill ?? config.GetBuildingCost(type), config, available),
        _ => OfGround(rejection) ?? "Can't build here",
    };

    /// <summary>What is wrong with the ground a building would stand on; null when <paramref name="rejection"/> is about something else.</summary>
    public static string? OfGround(PlacementRejection rejection) => rejection switch
    {
        PlacementRejection.OutOfBounds => "Outside playable bounds",
        PlacementRejection.NearRamp => "Too close to a Ramp",
        PlacementRejection.InFogOfWar => "In fog of war",
        PlacementRejection.BlockedByUnit => "Blocked by Unit",
        PlacementRejection.BlockedByBuilding => "Blocked by building",
        PlacementRejection.BlockedByDeposit => "Blocked by Deposit",
        PlacementRejection.DepositNotCovered => "Cover the whole Deposit",
        PlacementRejection.BlockedByObstacle => "Blocked by terrain",
        PlacementRejection.UnbuildableGround => "Unbuildable ground",
        PlacementRejection.OnRailBed => "Rail-bed lies there: tear it up first",
        PlacementRejection.NeedsStake => "Needs your stake here first",
        PlacementRejection.NoClaimFree => "No Claim free: raise a Charter at your HQ",
        PlacementRejection.Staked => "Already staked",
        PlacementRejection.TooEarlyForHero => "Heroes come later in the match",
        PlacementRejection.NotEnoughCredits => "Not enough Credits",
        PlacementRejection.PlaceHeld => "This Claim is in dispute: have a Worker stand at it and read the stake",
        PlacementRejection.NeedsTier => "Your HQ needs a higher Tier for that",
        PlacementRejection.NeedsTechnology => "You need to study something first for that",
        PlacementRejection.NeedsOpenGround => "Needs High ground, or no trees close by",
        PlacementRejection.NeedsItsGround => "The ground is frozen here: put it round a hot spring",
        PlacementRejection.InGlade => "A Glade is there: only a Camp stands in one",
        PlacementRejection.NeedsPeople => "Nobody here wants one",
        PlacementRejection.NeedsOpenGlade => "Only inside an open Glade with something left to choose",
        PlacementRejection.NeedsEmptiedGlade => "Only inside an emptied Glade as dangerous as its description says, one in each",
        PlacementRejection.NeedsGladeLesson => "Only somebody who found it in a Glade can build that",
        PlacementRejection.NeedsUsedUpDeposit => "Needs a used-up Deposit under all of it, where no pit has fallen in",
        PlacementRejection.NeedsHighGround => "Needs High ground",
        PlacementRejection.NeedsDriveSpot => "Nothing turns it here: put it beside Water or Gas, or at the top of a Cliff",
        PlacementRejection.NeedsCliff => "Turn its front to the edge of a Cliff, over level ground",
        PlacementRejection.NeedsHost => "Needs a building of yours with Goods right beside it",
        PlacementRejection.NeedsRock => "Needs a rock right beside it: Cliffs and long ridges are too big to blow up",
        PlacementRejection.NoWayThere => "No way leads there, and none can be cut",
        PlacementRejection.ClosesLastWay => "Would close the last way between the HQs",
        _ => null,
    };

    public const string AnotherHeroAlive = "Your other Hero is alive";

    /// <summary>"HQ limit reached (2)"; for a Hero building, that a Side has only one of either.</summary>
    public static string LimitReached(DefinitionId type, BuildingCatalog buildings) =>
        buildings.Find(type) is { IsHeroHome: true } ? "You can have only one Hero building" : $"{buildings.GetDisplayName(type)} limit reached ({buildings.Find(type)?.MaxPerSide ?? 0})";

    private static string Shortage(GoodAmounts bill, MatchConfig config, GoodAmounts available)
    {
        // The missing amounts: "Need 12 more Ore", "Need 5 more Wood and 12 more Ore".
        string missing = config.Goods.FormatMissing(bill, available, "more ");
        return string.IsNullOrEmpty(missing) ? "Not enough goods" : $"Need {missing}";
    }
}
