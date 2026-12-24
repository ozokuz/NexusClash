using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Orders;

namespace NexusClash.Systems.Orders;

/// <summary>
/// The UI text of each <see cref="OrderRejection"/>, worded for the order it refused: the cursor and
/// notice messages, the Bot's notes and a LAN Guest's feedback all read it from the outcome.
/// </summary>
public static class OrderRejectionText
{
    public const string HqNeedsAnotherHq = "An HQ can be Deconstructed only while you have another finished HQ";
    public const string CannotDemolishHq = "An HQ can't be Demolished";
    public const string NotDeconstructing = "Not being Deconstructed";
    public const string AlreadyDeconstructing = "Already being Deconstructed";
    public const string BuildingGone = "That building is gone";
    public const string QueueAfterLoopingOrder = "Nothing can follow Assign to Station";
    public const string NotQueueable = "That order can't be queued";
    public const string WorkersOnly = "Only Workers can take that order";
    public const string CombatRobotsOnlyRearm = "Only Combat robots can rearm";
    public const string OnlyCombatRobotsHaveAutoRearm = "Only Combat robots have Auto-rearm";

    /// <summary>What a text calls the building a Robot Rearms at when its Faction has none for its weapon.</summary>
    public const string UnnamedRearmBuilding = "building to Rearm at";

    /// <summary>The text for <paramref name="outcome"/>'s rejection; empty when it has none.</summary>
    public static string Format(OrderOutcome outcome, Building? target = null, bool queued = false, string? cargo = null, string? stationGood = null, string? rearmBuilding = null) =>
        Format(outcome.Kind, outcome.Rejection, target, queued, cargo, stationGood, rearmBuilding);

    /// <summary>The text for <paramref name="rejection"/> of an order of <paramref name="kind"/> on <paramref name="target"/>.</summary>
    /// <remarks><paramref name="cargo"/> and <paramref name="stationGood"/> name the Goods in the cargo refusals when known,
    /// and <paramref name="rearmBuilding"/> the building the ordered Robots Rearm at in the Rearm refusals.</remarks>
    public static string Format(
        MatchOrderKind kind, OrderRejection rejection, Building? target = null, bool queued = false, string? cargo = null, string? stationGood = null,
        string? rearmBuilding = null) => rejection switch
        {
            OrderRejection.None => string.Empty,
            OrderRejection.MatchEnded => "Match has ended",
            OrderRejection.SideDefeated => "You have been Defeated",
            OrderRejection.NotOwned => NotOwned(kind),
            OrderRejection.NoRobots => "No valid Robots selected",
            OrderRejection.InvalidTarget => kind switch
            {
                MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish => BuildingGone,
                MatchOrderKind.EnqueueRobot or MatchOrderKind.CancelWaitingRobot or MatchOrderKind.PauseRobotFactory
                    or MatchOrderKind.PauseAutomaticFactory => "Invalid Factory",
                _ => "Invalid target",
            },
            OrderRejection.FriendlyTarget => "Cannot attack friendly entity",
            OrderRejection.TargetNotVisible => "Target not visible",
            OrderRejection.TargetUnreachable => "Target unreachable",
            OrderRejection.DestinationUnreachable => "Destination unreachable",
            // A point off the map (or no number at all) is invalid; to the player a Move there just can't be reached.
            OrderRejection.InvalidOrder when kind is MatchOrderKind.Move or MatchOrderKind.AttackMove => "Destination unreachable",
            OrderRejection.NotAWorker => queued ? WorkersOnly : kind switch
            {
                MatchOrderKind.Build => "Only Workers can build",
                MatchOrderKind.DeliverCargo => "Only Workers can deliver cargo",
                MatchOrderKind.Attack => "Only Workers can perform melee attacks",
                _ => "Only Workers can work Resource Stations",
            },
            OrderRejection.NotACombatRobot => kind switch
            {
                MatchOrderKind.SetAutoRearm => OnlyCombatRobotsHaveAutoRearm,
                MatchOrderKind.Attack => "Only Combat robots can attack",
                _ => CombatRobotsOnlyRearm,
            },
            OrderRejection.NotAStation => "Not a Resource Station",
            OrderRejection.StationUnderConstruction => "Station under construction",
            OrderRejection.NoCargo => stationGood != null ? $"No {stationGood} cargo to deliver" : "No cargo to deliver",
            OrderRejection.CargoMismatch => target != null ? $"Cargo does not match {target.DisplayName}" : "Cargo does not match the Station",
            OrderRejection.StationUnreachable => "Station unreachable",
            OrderRejection.NoCargoStation => cargo != null ? $"No reachable {cargo} Station for cargo" : "No reachable Station for cargo",
            OrderRejection.NoReachableDeposit => "No reachable Deposit in range",
            OrderRejection.InvalidConstructionSite => "Invalid Construction site",
            OrderRejection.AlreadyComplete => "Building already complete",
            OrderRejection.ConstructionSiteUnreachable => "Construction site unreachable",
            OrderRejection.MagazineEmpty => "Magazine empty",
            OrderRejection.MagazineFull => "Magazine already full",
            OrderRejection.NotAMunitionsFactory => $"Not {WithArticle(rearmBuilding ?? UnnamedRearmBuilding)}",
            OrderRejection.MunitionsFactoryUnderConstruction => $"{rearmBuilding ?? "Building"} under construction",
            OrderRejection.MunitionsFactoryUnreachable => $"{rearmBuilding ?? "Building"} unreachable",
            OrderRejection.NoReachableMunitionsFactory => $"No reachable {rearmBuilding ?? UnnamedRearmBuilding}",
            OrderRejection.NotQueueable => NotQueueable,
            OrderRejection.AfterLoopingOrder => QueueAfterLoopingOrder,
            OrderRejection.NotAFactory => "Invalid Factory",
            OrderRejection.NotARobotFactory => "Invalid Robot Factory",
            OrderRejection.NotOperational => "Factory not operational",
            OrderRejection.InvalidRobotType => "Invalid Robot type",
            OrderRejection.RobotNotProducedHere => "This Factory cannot make that Robot",
            OrderRejection.BuildingNotInFaction => "Your Faction cannot build that",
            OrderRejection.InvalidWaitingIndex => "Nothing waiting there",
            OrderRejection.QueueFull => "Production queue is full",
            OrderRejection.AlreadySet => string.Empty,
            OrderRejection.AlreadyDeconstructing => AlreadyDeconstructing,
            OrderRejection.NotDeconstructing => NotDeconstructing,
            OrderRejection.UnderAttack => target != null && GodotObject.IsInstanceValid(target)
                ? $"Under attack: wait {Mathf.CeilToInt(target.UnderAttackSecondsRemaining)} s"
                : "Under attack",
            OrderRejection.HqNeedsAnotherHq => HqNeedsAnotherHq,
            OrderRejection.CannotDemolishHq => CannotDemolishHq,
            OrderRejection.NoSpawnRoom => "No room to spawn",
            _ => "Can't do that",
        };

    private static string WithArticle(string name) => $"{("AEIOUaeiou".Contains(name[0]) ? "an" : "a")} {name}";

    private static string NotOwned(MatchOrderKind kind) => kind switch
    {
        MatchOrderKind.AssignWorker => "Cannot assign to enemy building",
        MatchOrderKind.DeliverCargo => "Cannot deliver to enemy building",
        MatchOrderKind.Build => "Cannot build enemy building",
        MatchOrderKind.Rearm => "Cannot rearm at enemy building",
        MatchOrderKind.EnqueueRobot or MatchOrderKind.CancelWaitingRobot or MatchOrderKind.PauseRobotFactory
            or MatchOrderKind.PauseAutomaticFactory => "Cannot control enemy Factory",
        MatchOrderKind.Deconstruct or MatchOrderKind.CancelDeconstruct or MatchOrderKind.Demolish => "Cannot control an enemy building",
        _ => "Cannot command enemy Robots",
    };
}
