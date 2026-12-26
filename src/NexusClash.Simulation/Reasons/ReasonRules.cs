using System.Collections.Generic;
using System.Collections.Immutable;

namespace NexusClash.Simulation.Reasons;

/// <summary>
/// Every reason a building can stand still for. A system that adds one writes its rules in a class of its own and names them here, in front of
/// those it matters more than; no other rule, the wire form and the panel don't change. Only its words go into the game's ReasonText.
/// </summary>
internal static class ReasonRules
{
    public static ImmutableArray<ReasonRule> All { get; } =
    [
        // Is it at work at all, and has it what it needs?
        .. FoodReasons.Rules,
        .. CareReasons.Rules,
        .. TierReasons.Rules,
        .. WorkReasons.Rules,
        .. PowerReasons.LastRules,
        .. WorkshopReasons.LastRules,

        // Where is what it lacks?
        .. LineReasons.UnderWay,
        .. SupplyReasons.Rules,

        // Why doesn't anybody carry it? A line or a link goes from one circle to another, so both come before them.
        .. LineReasons.Rules,
        .. LinkReasons.Rules,
        .. CircleReasons.Rules,

        .. RoadReasons.Rules,
        .. WorkshopReasons.WasteRules,
        .. HaulerReasons.Rules,
    ];
}
