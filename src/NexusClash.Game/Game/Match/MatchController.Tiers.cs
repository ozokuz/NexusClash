using System;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Match;

/// <summary>What a Side may build and make so far, for the build bar and the panels: the same answer the match gives an Order (<see cref="BuildRights"/>), read from the view so that a Guest has it too.</summary>
public sealed partial class MatchController
{
    /// <summary>Raised when an HQ closed for its next Tier or opened with it, which everybody hears, or when the viewer's other HQ took over.</summary>
    public event Action<TickEvent>? TierNews;

    /// <summary>Whether <paramref name="side"/> may build or make <paramref name="id"/> as far as its Faction and its Tier go.</summary>
    /// <param name="isBuilding">True for a building to be placed.</param>
    public Permission MayMake(SideId side, DefinitionId id, bool isBuilding = false) =>
        side == SideId.Neutral || Config == null || Definitions == null || LastView?.SideOf(side) is not { } state ? new Permission(LockReason.None)
        : isBuilding && Definitions.ModeOrDefault(Config.Mode).Events?.Peoples?.IsForNobody(id, LastView.Peoples.Select(people => people.People)) == true ? new Permission(LockReason.NeedsPeople)
        : Definitions.RightsOf(Config.FactionOf(side).Id, Config.Mode).Of(id, state.Progress, isBuilding);

    /// <summary>The most Units <paramref name="side"/> may have, however much Housing it builds: its Faction's cap, or that of its Tier.</summary>
    public int MostUnitsOf(SideId side) =>
        Definitions?.RightsOf(Config.FactionOf(side).Id, Config.Mode).Tiers is { Count: > 0 } tiers && LastView?.SideOf(side) is { } state ? tiers[state.Progress.Tier].UnitCap
        : Config.FactionOf(side).UnitCap;

    /// <summary>"Needs Settlement" for what <paramref name="side"/> may not build or make yet; null for what it may.</summary>
    public string? LockTextOf(SideId side, DefinitionId id, bool isBuilding = false) => MayMake(side, id, isBuilding) switch
    {
        { Lock: LockReason.NeedsTier, Tier: int tier } => $"Needs {Config.TierNameOf(side, tier)}",
        { Lock: LockReason.NeedsPeople } => "Nobody here wants one",
        { Lock: LockReason.NotInFaction } => "Your Faction cannot build that",
        _ => null,
    };
}
